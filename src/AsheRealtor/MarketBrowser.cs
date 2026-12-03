using System.Numerics;
using AsheRealtor.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using static AsheRealtor.RealtorStyle;

namespace AsheRealtor;

internal sealed class MarketBrowser
{
    private static readonly int[] Districts = [339, 340, 341, 641, 979];
    private static readonly string[] DistrictNames = Districts.Select(DemoCatalogue.DistrictName).ToArray();
    private static readonly string[] Wards = ["All wards", .. Enumerable.Range(1, 30).Select(i => $"Ward {i}")];
    private static readonly string[] Divisions = ["Main division", "Subdivision"];
    private static readonly string[] SortNames = ["Featured", "Price: low to high", "Price: high to low"];
    private static readonly PropertyKind[] PropertyKinds = Enum.GetValues<PropertyKind>();
    private readonly ListingMode mode;
    private readonly DistrictMap map;
    private readonly IReadOnlyList<string> worlds;
    private readonly Func<int, ImTextureID?>? districtPicture;
    private readonly HashSet<PropertyKind> kinds = [];
    private readonly HashSet<int> markedPlots = [];
    private readonly ListingAuctions? auctions;
    private readonly ListingDetails listingPage;
    private int auctionRevision;
    private float? returnToScroll;
    private bool openDetailAtTop;
    private string world = DemoCatalogue.DefaultWorld;
    private string search = string.Empty;
    private string worldSearch = string.Empty;
    private int district;
    private int ward;
    private int division;
    private int sort;
    private bool dirty = true;
    private bool compactList;
    private bool scrollToTop;
    private int? focusedPlot;
    private PropertyListing? detail;
    private PropertyListing? selected;
    private IReadOnlyList<PropertyListing> matches = [];

    public MarketBrowser(ListingMode mode, DistrictMap map, IReadOnlyList<string> worlds, Func<int, ImTextureID?>? districtPicture,
        Func<string, ImTextureID?>? galleryTexture, Action<string, bool>? heading)
    {
        this.mode = mode;
        this.map = map;
        this.worlds = worlds;
        this.districtPicture = districtPicture;
        auctions = mode == ListingMode.Buy ? new ListingAuctions() : null;
        listingPage = new ListingDetails(new ListingGallery(path => galleryTexture?.Invoke(path)), auctions, heading);
    }

    private static float Px(float value) => value * ImGuiHelpers.GlobalScale;

    public void Draw()
    {
        ImGui.PushID((int)mode);
        try
        {
            if (auctions is not null)
            {
                auctions.Tick();
                if (auctionRevision != auctions.Revision)
                {
                    auctionRevision = auctions.Revision;
                    dirty = true;
                }
            }
            if (detail is not null)
            {
                DrawDetail(detail);
                return;
            }
            ImGui.Spacing();
            ImGui.TextUnformatted(mode == ListingMode.Buy ? "FC estates for sale" : "Homes for rent");
            ImGui.SameLine();
            ImGui.TextColored(Secondary, "Dummy data");
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Fictional listings on Cactuar, Balmung and Odin.");
            var width = ImGui.GetContentRegionAvail().X;
            DrawLocations(width);
            DrawSearchAndTypes(width);
            RefreshResults();
            ImGui.Separator();
            ImGui.Spacing();
            var compact = width < Px(790);
            if (compact)
            {
                if (Choice("Map", !compactList)) compactList = false;
                ImGui.SameLine();
                if (Choice("List", compactList)) compactList = true;
            }
            var height = Math.Max(ImGui.GetContentRegionAvail().Y - Px(2), Px(270));
            if (compact)
            {
                if (compactList) DrawResults(new Vector2(0, height));
                else DrawMap(new Vector2(width, height), true);
            }
            else
            {
                DrawMap(new Vector2(MathF.Floor(width * .57f), height), false);
                ImGui.SameLine();
                DrawResults(new Vector2(0, height));
            }
        }
        finally { ImGui.PopID(); }
    }

    private void DrawLocations(float width)
    {
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var oneLine = width >= Px(620);
        var pair = MathF.Floor((width - gap) * .48f);
        var unit = (width - gap * 3) / 4;
        ImGui.BeginGroup();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("World");
        ImGui.SetNextItemWidth(oneLine ? unit : pair);
        if (ImGui.BeginCombo("##World", world.Length == 0 ? "All worlds" : world))
        {
            if (ImGui.IsWindowAppearing()) worldSearch = string.Empty;
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##worldSearch", "Find a world", ref worldSearch, 64);
            if (ImGui.Selectable("All worlds", world.Length == 0)) SetWorld(string.Empty);
            foreach (var candidate in worlds)
                if (candidate.Contains(worldSearch, StringComparison.OrdinalIgnoreCase) && ImGui.Selectable(candidate, candidate == world))
                    SetWorld(candidate);
            ImGui.EndCombo();
        }
        ImGui.EndGroup();
        ImGui.SameLine();
        LocationCombo("District", DistrictNames, ref district, oneLine ? unit * 1.18f : width - pair - gap);
        if (oneLine) ImGui.SameLine();
        LocationCombo("Ward", Wards, ref ward, oneLine ? unit * .78f : pair);
        ImGui.SameLine();
        LocationCombo("Division", Divisions, ref division, oneLine ? unit * 1.04f : width - pair - gap);
    }

    private void LocationCombo(string label, string[] options, ref int index, float width)
    {
        ImGui.BeginGroup();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        ImGui.SetNextItemWidth(width);
        if (ImGui.Combo($"##{label}", ref index, options, options.Length)) FilterChanged();
        ImGui.EndGroup();
    }

    private void SetWorld(string value)
    {
        if (world == value) return;
        world = value;
        FilterChanged();
    }

    private void DrawSearchAndTypes(float width)
    {
        ImGui.Spacing();
        var wide = width >= Px(780);
        ImGui.SetNextItemWidth(wide ? Math.Min(width * .35f, Px(335)) : -1);
        if (ImGui.InputTextWithHint("##listingSearch", "Search listings or addresses", ref search, 100))
            FilterChanged();
        if (wide) ImGui.SameLine();
        if (Choice("All types", kinds.Count == 0))
        {
            kinds.Clear();
            FilterChanged();
        }
        foreach (var kind in PropertyKinds)
        {
            var label = kind == PropertyKind.Apartment ? "Apartments" : kind.ToString();
            var nextWidth = ImGui.CalcTextSize(label).X + ImGui.GetStyle().FramePadding.X * 2;
            if (ImGui.GetItemRectMax().X + ImGui.GetStyle().ItemSpacing.X + nextWidth <=
                ImGui.GetCursorScreenPos().X + width)
                ImGui.SameLine();
            if (!Choice(label, kinds.Contains(kind))) continue;
            if (!kinds.Add(kind)) kinds.Remove(kind);
            if (kinds.Count == PropertyKinds.Length) kinds.Clear();
            FilterChanged();
        }
    }

    private static bool Choice(string label, bool selected)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, selected ? Selected : Panel);
        ImGui.PushStyleColor(ImGuiCol.Border, selected ? Accent : Border);
        ImGui.PushStyleColor(ImGuiCol.Text, selected ? Accent : Ink);
        try { return ImGui.Button(label); }
        finally { ImGui.PopStyleColor(3); }
    }

    private void FilterChanged()
    {
        dirty = true;
        focusedPlot = null;
        detail = null;
        scrollToTop = true;
    }

    private void RefreshResults()
    {
        if (!dirty) return;
        dirty = false;
        matches = DemoCatalogue.Search(new CatalogueFilter(mode, world, Districts[district], kinds,
            search, (ListingSort)sort, division == 1, ward == 0 ? null : ward),
            auctions is null ? null : row => auctions.Summary(row.Id).PriceGil);
        selected = DemoCatalogue.ResolveSelection(matches, selected?.Id);
        markedPlots.Clear();
        foreach (var row in matches)
            if (auctions is null || auctions.Summary(row.Id).IsOpen) markedPlots.Add(row.Plot ?? DistrictMap.Apartment);
    }

    private void DrawMap(Vector2 size, bool compact)
    {
        if (ImGui.BeginChild("##MapPanel", size, true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse))
        {
            var selectedPin = focusedPlot ?? (selected == null ? null : (int?)(selected.Plot ?? DistrictMap.Apartment));
            var clicked = map.Draw(Districts[district], division == 1, markedPlots, selectedPin, mode == ListingMode.Rent);
            if (clicked.HasValue)
            {
                focusedPlot = clicked.Value;
                selected = matches.FirstOrDefault(AtFocusedPlot);
                detail = null;
                scrollToTop = true;
                if (compact) compactList = true;
            }
        }
        ImGui.EndChild();
    }

    private void DrawResults(Vector2 size)
    {
        if (ImGui.BeginChild("##ListingPanel", size, true, ImGuiWindowFlags.AlwaysUseWindowPadding))
        {
            if (scrollToTop || returnToScroll.HasValue)
            {
                ImGui.SetScrollY(scrollToTop ? 0 : returnToScroll!.Value);
                scrollToTop = false;
                returnToScroll = null;
            }
            DrawDistrictPicture();
            DrawCards();
        }
        ImGui.EndChild();
    }

    private void DrawDistrictPicture()
    {
        if (districtPicture?.Invoke(Districts[district]) is not { } texture) return;
        var width = ImGui.GetContentRegionAvail().X;
        if (width < Px(80)) return;
        var height = Math.Clamp(width * .30f, Px(64), Px(138));
        var size = new Vector2(width, height);
        var start = ImGui.GetCursorScreenPos();
        ImGui.Dummy(size);
        var draw = ImGui.GetWindowDrawList();
        // Crop the native 2:1 panorama to the panel without stretching it.
        var aspect = width / height;
        var extent = new Vector2(Math.Min(1, aspect / 2), Math.Min(1, 2 / aspect)) * .5f;
        var center = new Vector2(.5f);
        draw.AddImage(texture, start, start + size, center - extent, center + extent);
        var band = ImGui.GetTextLineHeight() + Px(8);
        var captionBackground = new Vector4(Ink.X, Ink.Y, Ink.Z, .88f);
        draw.AddRectFilled(start + new Vector2(0, height - band), start + size, ImGui.GetColorU32(captionBackground));
        draw.AddText(start + new Vector2(Px(8), height - band + Px(4)), ImGui.GetColorU32(OnPrimary),
            $"{DistrictNames[district]} · District view");
    }

    private void DrawCards()
    {
        var count = focusedPlot.HasValue ? matches.Count(AtFocusedPlot) : matches.Count;
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(count == 1 ? "1 listing" : $"{count} listings");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(Math.Min(Px(160), ImGui.GetContentRegionAvail().X));
        if (ImGui.Combo("##Sort listings", ref sort, SortNames, SortNames.Length))
        {
            dirty = true;
            RefreshResults();
        }
        if (focusedPlot is { } plot)
        {
            ImGui.TextColored(Accent, plot == DistrictMap.Apartment ? "Apartment building" : $"Plot {plot}");
            ImGui.SameLine();
            if (ImGui.SmallButton("Show all plots")) { focusedPlot = null; scrollToTop = true; }
        }
        if (count == 0)
        {
            ImGui.Spacing();
            var emptyMessage = "No dummy listings match this search.";
            if (world.Length > 0 && !DemoCatalogue.Worlds.Contains(world))
                emptyMessage = $"There are no dummy listings on {world}. Try Cactuar, Balmung or Odin.";
            else if (mode == ListingMode.Buy && kinds.Count == 1 && kinds.Contains(PropertyKind.Apartment))
                emptyMessage = "Apartment listings are available under Rent.";
            ImGui.TextWrapped(emptyMessage);
            if (ImGui.Button("Reset filters")) ResetFilters();
            return;
        }
        ImGui.Spacing();
        // Selectable supplies the hit area and keyboard navigation; each card paints its own rounded surface.
        ImGui.PushStyleColor(ImGuiCol.Header, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, Vector4.Zero);
        try
        {
            foreach (var row in matches)
            {
                if (!AtFocusedPlot(row) || !DrawCard(row)) continue;
                selected = row;
                detail = row;
                returnToScroll = ImGui.GetScrollY();
                openDetailAtTop = true;
            }
        }
        finally { ImGui.PopStyleColor(3); }
    }

    private bool AtFocusedPlot(PropertyListing item) =>
        !focusedPlot.HasValue || (item.Plot ?? DistrictMap.Apartment) == focusedPlot.Value;

    private bool DrawCard(PropertyListing row)
    {
        var line = ImGui.GetTextLineHeightWithSpacing();
        var pad = Px(10);
        var width = Math.Max(1, ImGui.GetContentRegionAvail().X);
        var size = new Vector2(width, pad * 2 + line * 3);
        var p = ImGui.GetCursorScreenPos();
        var clicked = ImGui.Selectable($"##listing-{row.Id}", row == selected, ImGuiSelectableFlags.None, size);
        var draw = ImGui.GetWindowDrawList();
        var hovered = ImGui.IsItemHovered();
        var focused = ImGui.IsItemFocused();
        var isSelected = row == selected;
        var fill = isSelected ? Selected : hovered ? Hover : Panel;
        draw.AddRectFilled(p, p + size, ImGui.GetColorU32(fill), Px(6));
        draw.AddRect(p, p + size, ImGui.GetColorU32(focused || isSelected ? Accent : Border), Px(6), ImDrawFlags.None,
            Px(focused ? 2 : 1));
        if (isSelected)
            draw.AddRectFilled(p + new Vector2(0, Px(5)), p + new Vector2(Px(3), size.Y - Px(5)), ImGui.GetColorU32(Accent));
        var start = p + new Vector2(pad, pad);
        var plot = row.Plot is { } number ? $"Plot {number}" : $"Apt. {row.ApartmentNumber}";
        var address = $"{row.Kind} · {row.World} · Ward {row.Ward}, {plot}";
        draw.PushClipRect(p + new Vector2(pad, 0), p + size - new Vector2(pad, 0), true);
        var price = row.PriceLabel;
        if (auctions is not null)
        {
            var summary = auctions.Summary(row.Id);
            price = $"{summary.PriceGil:N0} gil · {ListingDetails.PriceCaption(summary)}";
        }
        draw.AddText(start, ImGui.GetColorU32(Accent), price);
        draw.AddText(start + new Vector2(0, line), ImGui.GetColorU32(Ink), row.Title);
        draw.AddText(start + new Vector2(0, line * 2), ImGui.GetColorU32(Secondary), address);
        draw.PopClipRect();
        if (hovered) ImGui.SetTooltip(row.Address);
        return clicked;
    }

    private void DrawDetail(PropertyListing row)
    {
        ImGui.Spacing();
        var back = ImGui.Button("Back to listings");
        ImGui.SameLine();
        var showOnMap = ImGui.Button("Show on map");
        if (back || showOnMap)
        {
            compactList = back;
            detail = null;
            return;
        }
        var badgeWidth = ImGui.CalcTextSize("Dummy data").X;
        var right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
        if (ImGui.GetItemRectMax().X + Px(12) + badgeWidth <= right)
            ImGui.SameLine(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - badgeWidth);
        ImGui.TextColored(Secondary, "Dummy data");
        if (ImGui.BeginChild("##ListingDetails", Vector2.Zero, false, ImGuiWindowFlags.AlwaysUseWindowPadding))
        {
            if (openDetailAtTop)
            {
                ImGui.SetScrollY(0);
                openDetailAtTop = false;
            }
            listingPage.Draw(row);
        }
        ImGui.EndChild();
    }

    private void ResetFilters()
    {
        world = DemoCatalogue.DefaultWorld;
        district = ward = division = sort = 0;
        kinds.Clear();
        search = string.Empty;
        FilterChanged();
    }
}
