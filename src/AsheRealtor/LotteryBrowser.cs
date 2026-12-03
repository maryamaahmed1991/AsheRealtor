using System.Numerics;
using AsheRealtor.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using static AsheRealtor.RealtorStyle;

namespace AsheRealtor;

internal sealed class LotteryBrowser(DistrictMap map, Action<string, bool>? heading)
{
    private const string NoOpenPlots = "PaissaDB has reported no open FC lottery plots for these filters.";
    private readonly HashSet<int> markedPlots = [];
    private (int Ward, int Plot)? selected;
    private int? focusedPlot;
    private bool detailOpen;
    private bool compactList;
    private float? listScroll;
    private bool detailAtTop;

    internal bool HasDetail => detailOpen;

    public void ResetSelection()
    {
        selected = null;
        focusedPlot = null;
        detailOpen = false;
        listScroll = 0;
    }

    public bool DrawDetailIfOpen(string world, int territoryId, IReadOnlyList<PaissaPlot> current, string? status)
    {
        if (!detailOpen || selected is not { } key) return false;
        var now = DateTimeOffset.UtcNow;
        foreach (var row in current)
        {
            if (row.Ward != key.Ward || row.Plot != key.Plot || !row.IsOpenForEntryAt(now)) continue;
            ImGui.Spacing();
            var back = ImGui.Button("Back to plots");
            ImGui.SameLine();
            var showOnMap = ImGui.Button("Show on map");
            if (back || showOnMap)
            {
                detailOpen = false;
                compactList = back;
                return true;
            }
            if (ImGui.BeginChild("##LotteryDetail", Vector2.Zero, false, ImGuiWindowFlags.AlwaysUseWindowPadding))
            {
                if (detailAtTop)
                {
                    ImGui.SetScrollY(0);
                    detailAtTop = false;
                }
                DrawStatus(status);
                DrawDetail(world, territoryId, row);
            }
            ImGui.EndChild();
            return true;
        }

        ResetSelection();
        compactList = true;
        return false;
    }

    public void Draw(string world, int territoryId, bool subdivision, IReadOnlyList<PaissaPlot> matches,
        string? status, Action drawSort, Action resetFilters)
    {
        DrawStatus(status);
        if (world.Length == 0) return;
        if (selected is { } key && !matches.Any(row => row.Ward == key.Ward && row.Plot == key.Plot))
            selected = null;
        var width = ImGui.GetContentRegionAvail().X;
        var compact = width < Px(790);
        var waitingForResults = matches.Count == 0 && status is not null;
        if (compact && !waitingForResults)
        {
            if (Choice("Map", !compactList)) compactList = false;
            ImGui.SameLine();
            if (Choice("List", compactList)) compactList = true;
            if (!compactList && matches.Count == 0 && status is null)
                ImGui.TextWrapped(NoOpenPlots);
        }
        var height = Math.Max(ImGui.GetContentRegionAvail().Y - Px(2), Px(230));
        if (waitingForResults || !compact || !compactList)
        {
            var size = new Vector2(compact || waitingForResults ? width : MathF.Floor(width * .57f), height);
            if (ImGui.BeginChild("##LotteryMap", size, true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse))
            {
                markedPlots.Clear();
                foreach (var row in matches) markedPlots.Add(row.Plot);
                var clicked = map.Draw(territoryId, subdivision, markedPlots, focusedPlot ?? selected?.Plot, MapListingType.Lottery);
                if (clicked.HasValue && !waitingForResults)
                {
                    focusedPlot = clicked;
                    selected = null;
                    listScroll = 0;
                    if (compact) compactList = true;
                }
            }
            ImGui.EndChild();
            if (compact || waitingForResults) return;
            ImGui.SameLine();
        }

        if (ImGui.BeginChild("##LotteryResults", new Vector2(0, height), true, ImGuiWindowFlags.AlwaysUseWindowPadding))
        {
            if (listScroll.HasValue)
            {
                ImGui.SetScrollY(listScroll.Value);
                listScroll = null;
            }
            DrawPlots(territoryId, matches, status, drawSort, resetFilters);
        }
        ImGui.EndChild();
    }

    private void DrawPlots(int territoryId, IReadOnlyList<PaissaPlot> matches, string? status, Action drawSort, Action resetFilters)
    {
        var count = focusedPlot is { } plot ? matches.Count(row => row.Plot == plot) : matches.Count;
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(count == 1 ? "1 lottery plot" : $"{count} lottery plots");
        if (ImGui.GetContentRegionAvail().X > Px(230)) ImGui.SameLine();
        drawSort();
        if (focusedPlot is { } focus)
        {
            ImGui.TextColored(Accent, focus == DistrictMap.Apartment ? "Apartment building" : $"Plot {focus}");
            ImGui.SameLine();
            if (ImGui.SmallButton("Show all plots"))
            {
                focusedPlot = null;
                listScroll = 0;
            }
        }
        ImGui.Spacing();
        if (count == 0)
        {
            if (status is null)
            {
                ImGui.TextWrapped(NoOpenPlots);
                if (ImGui.Button("Reset filters")) resetFilters();
            }
            return;
        }

        foreach (var row in matches)
        {
            if (focusedPlot.HasValue && focusedPlot != row.Plot) continue;
            if (!DrawCard(territoryId, row)) continue;
            selected = (row.Ward, row.Plot);
            detailOpen = true;
            detailAtTop = true;
            listScroll = ImGui.GetScrollY();
        }
    }

    private bool DrawCard(int territoryId, PaissaPlot row)
    {
        var pad = Px(10);
        var line = ImGui.GetTextLineHeightWithSpacing();
        var size = new Vector2(Math.Max(1, ImGui.GetContentRegionAvail().X), 2 * pad + line * 5);
        var p = ImGui.GetCursorScreenPos();
        var current = selected == (row.Ward, row.Plot);
        var clicked = ImGui.Selectable($"##lottery-{territoryId}-{row.Ward}-{row.Plot}", current, ImGuiSelectableFlags.None, size);
        if (!ImGui.IsItemVisible()) return clicked;
        var hovered = ImGui.IsItemHovered();
        var focused = ImGui.IsItemFocused();
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(p, p + size, ImGui.GetColorU32(current ? Selected : hovered ? Hover : Panel), Px(6));
        draw.AddRect(p, p + size, ImGui.GetColorU32(current || focused ? Accent : Border), Px(6), ImDrawFlags.None, Px(focused ? 2 : 1));
        var start = p + new Vector2(pad);
        draw.PushClipRect(start - new Vector2(0, pad), p + size - new Vector2(pad, 0), true);
        draw.AddText(start, ImGui.GetColorU32(Ink), $"{row.Kind} · Ward {row.Ward}, Plot {row.Plot}");
        draw.AddText(start + new Vector2(0, line), ImGui.GetColorU32(Accent), $"{row.PriceGil:N0} gil · Fixed price");
        draw.AddText(start + new Vector2(0, line * 2), ImGui.GetColorU32(Secondary), Entries(row.EntryCount));
        draw.AddText(start + new Vector2(0, line * 3), ImGui.GetColorU32(Secondary),
            row.EntryDeadline is { } deadline ? $"Closes {deadline.ToLocalTime():MMM d, HH:mm} local" : "Closing time unknown");
        draw.AddText(start + new Vector2(0, line * 4), ImGui.GetColorU32(Secondary),
            row.LastObservedAt is { } observed ? $"Observed {observed.ToLocalTime():MMM d, HH:mm} local" : "Observation time unknown");
        draw.PopClipRect();
        if (hovered) ImGui.SetTooltip($"PaissaDB · Last observation\n{LocalTime(row.LastObservedAt)}");
        return clicked;
    }

    private void DrawDetail(string world, int territoryId, PaissaPlot row)
    {
        ImGui.TextColored(Accent, "Housing lottery · PaissaDB");
        Heading($"Ward {row.Ward}, Plot {row.Plot}", true);
        ImGui.TextWrapped($"{world} · {DemoCatalogue.DistrictName(territoryId)} · {(row.IsSubdivision ? "Subdivision" : "Main division")}");
        ImGui.Spacing();
        ImGui.TextColored(Secondary, "Fixed plot price");
        Heading($"{row.PriceGil:N0} gil", true);
        ImGui.Spacing();
        ImGui.Separator();
        var columns = ImGui.GetContentRegionAvail().X >= Px(590) ? 2 : 1;
        if (ImGui.BeginTable("##lottery-plot-facts", columns))
        {
            Fact("Plot size", row.Kind.ToString());
            Fact("Eligible buyers", row.IndividualEligible ? "Free companies and individuals" : "Free companies only");
            Fact("Entry deadline", LocalTime(row.EntryDeadline));
            Fact("Lottery entries", Entries(row.EntryCount));
            Fact("Last observed by PaissaDB", LocalTime(row.LastObservedAt));
            ImGui.EndTable();
        }
        ImGui.Separator();
        ImGui.Spacing();
        Heading("Paid in game", false);
        ImGui.TextWrapped("Visit the plot's placard during the entry period. Confirm eligibility and deposit the full plot price there to enter for your free company.");
    }

    private static void Fact(string label, string value)
    {
        ImGui.TableNextColumn();
        ImGui.TextColored(Secondary, label);
        ImGui.TextWrapped(value);
        ImGui.Spacing();
    }

    private static void DrawStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return;
        ImGui.TextWrapped(status);
        ImGui.Spacing();
    }

    private void Heading(string text, bool large)
    {
        if (heading is null) ImGui.TextUnformatted(text);
        else heading(text, large);
    }

    private static string Entries(int? count) => count switch
    {
        null => "Entry count unknown",
        1 => "1 entry observed",
        _ => $"{count:N0} entries observed"
    };

    private static string LocalTime(DateTimeOffset? value) =>
        value is { } date ? $"{date.ToLocalTime():ddd, MMM d, yyyy HH:mm zzz} local" : "Unknown";

    private static float Px(float value) => value * ImGuiHelpers.GlobalScale;
}
