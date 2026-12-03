using System.Text.Json;
using System.Text.Json.Serialization;

namespace AsheRealtor.Core;

public sealed record PaissaPlot(int Ward, int Plot, PropertyKind Kind, long PriceGil, bool IndividualEligible,
    int? EntryCount, int? Phase, DateTimeOffset? EntryDeadline, DateTimeOffset? LastObservedAt)
{
    public bool IsSubdivision => Plot > 30;

    public bool IsOpenForEntryAt(DateTimeOffset now) =>
        Phase == 1 && EntryDeadline > now && (LastObservedAt is null || LastObservedAt <= now);
}

public sealed record PaissaDistrictReport(int WorldId, int TerritoryId, DateTimeOffset? FetchedAt,
    IReadOnlyList<PaissaPlot> Plots, DateTimeOffset NextCheckAt, string? Error = null)
{
    public DateTimeOffset? RetryAt => Error is null ? null : NextCheckAt;
    public bool IsStaleAt(DateTimeOffset now) => Error is not null || FetchedAt is null || now >= NextCheckAt;
}

internal sealed class PaissaDistrictResponse
{
    [JsonPropertyName("id")] public int? Id { get; init; }
    [JsonPropertyName("open_plots")] public List<ReportedPlot?>? OpenPlots { get; init; }

    internal IReadOnlyList<PaissaPlot> ReadPlots(int worldId, int territoryId)
    {
        if (Id != territoryId || OpenPlots is null)
            throw new JsonException("The district response did not contain the requested district and its plot list.");

        // Resolve duplicate observations first so a newer ineligible or closed report supersedes an older one.
        var latest = new Dictionary<(int Ward, int Plot), ReportedPlot>();
        foreach (var row in OpenPlots)
        {
            if (row?.WorldId != worldId || row.DistrictId != territoryId ||
                row.Ward is not (>= 0 and < 30) || row.Plot is not (>= 0 and < 60))
                continue;
            var key = (row.Ward.Value, row.Plot.Value);
            if (!latest.TryGetValue(key, out var previous) ||
                (row.LastObservedAt ?? DateTimeOffset.MinValue) >= (previous.LastObservedAt ?? DateTimeOffset.MinValue))
                latest[key] = row;
        }
        var plots = new List<PaissaPlot>(latest.Count);
        foreach (var row in latest.Values)
        {
            if (row.PurchaseSystem is not >= 0 || (row.PurchaseSystem.Value & 3) != 3 ||
                row.Size is not (>= 0 and <= 2) || row.Price is not > 0)
                continue;
            plots.Add(new PaissaPlot(row.Ward!.Value + 1, row.Plot!.Value + 1, (PropertyKind)row.Size.Value,
                row.Price.Value, (row.PurchaseSystem.Value & 4) != 0, row.Entries >= 0 ? row.Entries : null,
                row.Phase is >= 1 and <= 3 ? row.Phase : null, FromUnix(row.Until), row.LastObservedAt));
        }
        return plots.AsReadOnly();
    }

    private static DateTimeOffset? FromUnix(double? seconds) =>
        seconds is > 0 and <= 253402300799 ? DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds.Value * 1000)) : null;

    internal sealed class ReportedPlot
    {
        [JsonPropertyName("world_id")] public int? WorldId { get; init; }
        [JsonPropertyName("district_id")] public int? DistrictId { get; init; }
        [JsonPropertyName("ward_number")] public int? Ward { get; init; }
        [JsonPropertyName("plot_number")] public int? Plot { get; init; }
        [JsonPropertyName("size")] public int? Size { get; init; }
        [JsonPropertyName("price")] public long? Price { get; init; }
        [JsonPropertyName("purchase_system")] public int? PurchaseSystem { get; init; }
        [JsonPropertyName("lotto_entries")] public int? Entries { get; init; }
        [JsonPropertyName("lotto_phase")] public int? Phase { get; init; }
        [JsonPropertyName("lotto_phase_until")] public double? Until { get; init; }
        [JsonPropertyName("last_updated_time")] public double? LastUpdated { get; init; }
        internal DateTimeOffset? LastObservedAt => FromUnix(LastUpdated);
    }
}
