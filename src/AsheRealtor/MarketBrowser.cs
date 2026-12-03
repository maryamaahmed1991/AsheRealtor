using System.Numerics;
using AsheRealtor.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using static AsheRealtor.RealtorStyle;

namespace AsheRealtor;

internal sealed class MarketBrowser
{
    private readonly ListingMode mode;
    private readonly DistrictMap map;
    private readonly MarketFilters filters;
    private readonly Func<int, ImTextureID?>? districtPicture;
    private readonly HashSet<int> markedPlots = [];
    private readonly ListingAuctions? auctions;
    private readonly ListingDetails listingPage;
    private int auctionRevision;
    private float? returnToScroll;
    private bool openDetailAtTop;
    private bool dirty = true;
    private bool compactList;
    private bool scrollToTop;
    private int? focusedPlot;
    private PropertyListing? detail;
    private PropertyListing? selected;
    private IReadOnlyList<PropertyListing> matches = [];

    public MarketBrowser(ListingMode mode, DistrictMap map, MarketFilters filters, Func<int, ImTextureID?>? districtPicture,
        Func<string, ImTextureID?>? galleryTexture, Action<string, bool>? heading, Func<string>? alias = null)
    {
        this.mode = mode;
        this.map = map;
        this.filters = filters;
        this.districtPicture = districtPicture;
        auctions = mode == ListingMode.Buy ? new ListingAuctions() : null;
        listingPage = new ListingDetails(new ListingGallery(path => galleryTexture?.Invoke(path)), auctions, heading, alias);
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
            if (filters.Draw(width)) FilterChanged();
            RefreshResults();
            ImGui.Separator();
            ImGui.Spacing();
            var compact = mode == ListingMode.Rent && width < Px(790);
            if (compact)
            {
                if (Choice("Map", !compactList)) compactList = false;
                ImGui.SameLine();
                if (Choice("List", compactList)) compactList = true;
            }
            var height = Math.Max(ImGui.GetContentRegionAvail().Y - Px(2), Px(270));
            if (mode == ListingMode.Buy)
                DrawResults(new Vector2(0, height));
            else if (compact)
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
        matches = DemoCatalogue.Search(filters.Query(mode),
            auctions is null ? null : row => auctions.Summary(row.Id).PriceGil);
        selected = mode == ListingMode.Buy ? matches.FirstOrDefault(row => row.Id == selected?.Id)
            : DemoCatalogue.ResolveSelection(matches, selected?.Id);
        if (mode == ListingMode.Buy) return;
        markedPlots.Clear();
        foreach (var row in matches.OfType<RentalListing>())
            markedPlots.Add(row.Plot ?? DistrictMap.Apartment);
    }

    private void DrawMap(Vector2 size, bool compact)
    {
        if (ImGui.BeginChild("##MapPanel", size, true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse))
        {
            var selectedPin = focusedPlot ?? (selected is RentalListing rental ? (int?)(rental.Plot ?? DistrictMap.Apartment) : null);
            var clicked = map.Draw(filters.TerritoryId, filters.Subdivision, markedPlots, selectedPin, MapListingType.Rental);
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
        if (districtPicture?.Invoke(filters.TerritoryId) is not { } texture) return;
        var width = ImGui.GetContentRegionAvail().X;
        if (width < Px(80)) return;
        var height = mode == ListingMode.Buy ? Math.Clamp(width * .25f, Px(80), Px(180)) :
            Math.Clamp(width * .30f, Px(64), Px(138));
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
            $"{filters.DistrictName} · District view");
    }

    private void DrawCards()
    {
        var count = focusedPlot.HasValue ? matches.Count(AtFocusedPlot) : matches.Count;
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(count == 1 ? "1 listing" : $"{count} listings");
        ImGui.SameLine();
        if (filters.DrawSort())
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
            if (filters.World.Length > 0 && !DemoCatalogue.Worlds.Contains(filters.World))
                emptyMessage = $"There are no dummy listings on {filters.World}. Try Cactuar, Balmung or Odin.";
            ImGui.TextWrapped(emptyMessage);
            if (ImGui.Button("Reset filters")) ResetFilters();
            return;
        }
        ImGui.Spacing();
        // Selectable supplies the hit area and keyboard navigation; each card paints its own rounded surface.
        ImGui.PushStyleColor(ImGuiCol.Header, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, Vector4.Zero);
        var grid = mode == ListingMode.Buy && ImGui.GetContentRegionAvail().X >= Px(690)
            && ImGui.BeginTable("##OwnerListingGrid", 2, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.NoSavedSettings);
        try
        {
            foreach (var row in matches)
            {
                if (!AtFocusedPlot(row)) continue;
                if (grid) ImGui.TableNextColumn();
                if (!DrawCard(row)) continue;
                selected = row;
                detail = row;
                returnToScroll = ImGui.GetScrollY();
                openDetailAtTop = true;
            }
        }
        finally
        {
            if (grid) ImGui.EndTable();
            ImGui.PopStyleColor(3);
        }
    }

    private bool AtFocusedPlot(PropertyListing item) =>
        !focusedPlot.HasValue || item is RentalListing rental && (rental.Plot ?? DistrictMap.Apartment) == focusedPlot.Value;

    private bool DrawCard(PropertyListing row)
    {
        var line = ImGui.GetTextLineHeightWithSpacing();
        var pad = Px(10);
        var width = Math.Max(1, ImGui.GetContentRegionAvail().X);
        var owner = row.Mode == ListingMode.Buy;
        var size = new Vector2(width, pad * 2 + line * (owner ? 4 : 3));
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
        draw.PushClipRect(p + new Vector2(pad, 0), p + size - new Vector2(pad, 0), true);
        if (owner && auctions is not null)
        {
            var summary = auctions.Summary(row.Id);
            draw.AddText(start, ImGui.GetColorU32(Ink), row.Title);
            draw.AddText(start + new Vector2(0, line), ImGui.GetColorU32(Accent), $"{summary.PriceGil:N0} gil · {ListingDetails.PriceCaption(summary)}");
            draw.AddText(start + new Vector2(0, line * 2), ImGui.GetColorU32(Secondary), $"{row.Kind} · {row.World} · {row.District}");
            draw.AddText(start + new Vector2(0, line * 3), ImGui.GetColorU32(Secondary), $"Seller · {row.SellerPseudonym}");
        }
        else if (row is RentalListing rental)
        {
            var plot = rental.Plot is { } number ? $"Plot {number}" : $"Apt. {rental.ApartmentNumber}";
            draw.AddText(start, ImGui.GetColorU32(Accent), row.PriceLabel);
            draw.AddText(start + new Vector2(0, line), ImGui.GetColorU32(Ink), row.Title);
            draw.AddText(start + new Vector2(0, line * 2), ImGui.GetColorU32(Secondary), $"{row.Kind} · {row.World} · Ward {rental.Ward}, {plot}");
        }
        draw.PopClipRect();
        if (hovered && row is RentalListing) ImGui.SetTooltip(row.Address);
        return clicked;
    }

    private void DrawDetail(PropertyListing row)
    {
        ImGui.Spacing();
        var back = ImGui.Button("Back to listings");
        var showOnMap = false;
        if (row is RentalListing)
        {
            ImGui.SameLine();
            showOnMap = ImGui.Button("Show on map");
        }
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
        filters.Reset();
        FilterChanged();
    }
}
