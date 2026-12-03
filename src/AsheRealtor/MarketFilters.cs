using AsheRealtor.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using static AsheRealtor.RealtorStyle;

namespace AsheRealtor;

internal sealed class MarketFilters(IReadOnlyList<string> worlds, bool lottery = false, bool owner = false)
{
    private static readonly int[] Districts = [339, 340, 341, 641, 979];
    private static readonly string[] DistrictNames = Districts.Select(DemoCatalogue.DistrictName).ToArray();
    private static readonly string[] Wards = ["All wards", .. Enumerable.Range(1, 30).Select(i => $"Ward {i}")];
    private static readonly string[] Divisions = ["Main division", "Subdivision"];
    private static readonly string[] SortNames = ["Featured", "Price: low to high", "Price: high to low"];
    private static readonly string[] LotterySortNames = ["Ward and plot", "Price: low to high", "Price: high to low"];
    private readonly PropertyKind[] propertyKinds = lottery || owner
        ? [PropertyKind.Small, PropertyKind.Medium, PropertyKind.Large] : Enum.GetValues<PropertyKind>();
    private readonly HashSet<PropertyKind> kinds = [];
    private string world = DemoCatalogue.DefaultWorld;
    private string search = string.Empty;
    private string worldSearch = string.Empty;
    private int district;
    private int ward;
    private int division;
    private int sort;
    private bool changed;

    public string World => world;
    public int TerritoryId => Districts[district];
    public string DistrictName => DistrictNames[district];
    public bool Subdivision => division == 1;
    public CatalogueFilter Query(ListingMode mode) =>
        new(mode, world, TerritoryId, kinds, search, (ListingSort)sort, owner ? null : Subdivision, owner || ward == 0 ? null : ward);

    public void CopyLocationFrom(MarketFilters other)
    {
        (world, district) = (other.world, other.district);
        ward = division = 0;
    }

    private static float Px(float value) => value * ImGuiHelpers.GlobalScale;

    public bool Draw(float width)
    {
        changed = false;
        DrawLocations(width);
        DrawSearchAndTypes(width);
        return changed;
    }

    public void Reset()
    {
        if (!lottery)
        {
            world = DemoCatalogue.DefaultWorld;
            district = 0;
        }
        ward = division = sort = 0;
        kinds.Clear();
        search = string.Empty;
    }

    public bool DrawSort()
    {
        var names = lottery ? LotterySortNames : SortNames;
        ImGui.SetNextItemWidth(Math.Min(Px(160), ImGui.GetContentRegionAvail().X));
        return ImGui.Combo("##Sort listings", ref sort, names, names.Length);
    }

    private void DrawLocations(float width)
    {
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var oneLine = !owner && width >= Px(620);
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
        if (owner) return;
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
        if (ImGui.Combo($"##{label}", ref index, options, options.Length)) changed = true;
        ImGui.EndGroup();
    }

    private void SetWorld(string value)
    {
        if (world == value) return;
        world = value;
        changed = true;
    }

    private void DrawSearchAndTypes(float width)
    {
        ImGui.Spacing();
        var wide = width >= Px(780);
        ImGui.SetNextItemWidth(wide ? Math.Min(width * .35f, Px(335)) : -1);
        var hint = owner ? "Search owner listings" : lottery ? "Search by size or address" : "Search listings or addresses";
        if (ImGui.InputTextWithHint("##listingSearch", hint, ref search, 100))
            changed = true;
        if (wide) ImGui.SameLine();
        if (Choice("All types", kinds.Count == 0))
        {
            kinds.Clear();
            changed = true;
        }
        foreach (var kind in propertyKinds)
        {
            var label = kind == PropertyKind.Apartment ? "Apartments" : kind.ToString();
            var nextWidth = ImGui.CalcTextSize(label).X + ImGui.GetStyle().FramePadding.X * 2;
            if (ImGui.GetItemRectMax().X + ImGui.GetStyle().ItemSpacing.X + nextWidth <=
                ImGui.GetCursorScreenPos().X + width)
                ImGui.SameLine();
            if (!Choice(label, kinds.Contains(kind))) continue;
            if (!kinds.Add(kind)) kinds.Remove(kind);
            if (kinds.Count == propertyKinds.Length) kinds.Clear();
            changed = true;
        }
    }
}
