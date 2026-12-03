using AsheRealtor.Core;
using Dalamud.Bindings.ImGui;

namespace AsheRealtor;

// All UI state is updated on the draw thread. Only PaissaLotteryService performs I/O.
internal sealed class LotteryMarket(DistrictMap map, IReadOnlyList<string> worlds, MarketFilters ownerFilters,
    IReadOnlyDictionary<string, int>? worldIds, PaissaLotteryService? service, Action<string, bool>? heading)
{
    private readonly MarketFilters filters = new(worlds, lottery: true);
    private readonly LotteryBrowser browser = new(map, heading);
    private (string World, int District)? location;
    private PaissaDistrictReport? report;
    private Task<PaissaDistrictReport>? pending;
    private CancellationTokenSource? stop;
    private IReadOnlyList<PaissaPlot> matches = [];
    private DateTimeOffset nextCheck;
    private DateTimeOffset nextExpiry = DateTimeOffset.MaxValue;
    private string? status;
    private bool dirty = true;
    private bool opened;

    public void Draw()
    {
        if (!opened)
        {
            filters.CopyLocationFrom(ownerFilters);
            opened = true;
        }
        ImGui.PushID("HousingLottery");
        try
        {
            if (browser.HasDetail)
            {
                Update();
                if (browser.DrawDetailIfOpen(filters.World, filters.TerritoryId, matches, status)) return;
            }
            ImGui.Spacing();
            ImGui.TextUnformatted("FC housing lottery");
            ImGui.SameLine();
            ImGui.TextColored(RealtorStyle.Secondary, "PaissaDB");
            if (filters.Draw(ImGui.GetContentRegionAvail().X)) FilterChanged();
            Update();
            ImGui.Separator();
            ImGui.Spacing();
            browser.Draw(filters.World, filters.TerritoryId, filters.Subdivision, matches, status, DrawSort, ResetFilters);
        }
        finally { ImGui.PopID(); }
    }

    public void Deactivate()
    {
        if (stop is null) return;
        stop.Cancel();
        stop.Dispose();
        stop = null;
        pending = null;
        nextCheck = DateTimeOffset.MinValue;
    }

    private void Update()
    {
        var now = DateTimeOffset.UtcNow;
        var worldId = worldIds?.GetValueOrDefault(filters.World) ?? 0;
        var key = (filters.World, filters.TerritoryId);
        if (location != key)
        {
            Deactivate();
            location = key;
            report = null;
            nextCheck = DateTimeOffset.MinValue;
            status = filters.World.Length == 0 ? "Choose a world to see its housing lottery."
                : worldId == 0 || service is null ? "PaissaDB is unavailable for this world." : null;
            dirty = true;
        }
        if (worldId > 0 && service is not null && pending is null && now >= nextCheck)
        {
            stop = new CancellationTokenSource();
            pending = service.LoadAsync(worldId, filters.TerritoryId, stop.Token);
            status = report?.FetchedAt is null ? "Loading this district from PaissaDB…"
                : "Refreshing PaissaDB. Showing the last district report.";
        }
        if (pending is { IsCompleted: true } finished)
        {
            pending = null;
            stop?.Dispose();
            stop = null;
            if (finished.IsCompletedSuccessfully)
            {
                report = finished.Result;
                nextCheck = report.NextCheckAt;
                status = report.Error is null ? null : WithRetry(report.Error);
            }
            else
            {
                _ = finished.Exception;
                nextCheck = now.AddMinutes(1);
                status = WithRetry("Could not load this district from PaissaDB.");
            }
            dirty = true;
        }
        if (!dirty && now < nextExpiry) return;
        dirty = false;
        matches = report is null ? [] : LotterySearch.Find(report.Plots, filters.Query(ListingMode.Buy), now);
        nextExpiry = matches.Count == 0 ? DateTimeOffset.MaxValue : matches.Min(p => p.EntryDeadline!.Value);
    }

    private string WithRetry(string reason)
    {
        var last = report?.FetchedAt is { } fetched ? $" Showing the report fetched {fetched.ToLocalTime():g}." : string.Empty;
        return $"{reason}{last} Next check at {nextCheck.ToLocalTime():t}.";
    }

    private void DrawSort()
    {
        if (filters.DrawSort()) dirty = true;
    }

    private void FilterChanged()
    {
        dirty = true;
        browser.ResetSelection();
    }

    private void ResetFilters()
    {
        filters.Reset();
        FilterChanged();
    }
}
