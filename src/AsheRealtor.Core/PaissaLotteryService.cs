using System.Net;
using System.Text.Json;

namespace AsheRealtor.Core;

/// <summary>Reads the selected district from PaissaDB. The caller owns the supplied HTTP client.</summary>
public sealed class PaissaLotteryService(HttpClient http, TimeProvider? clock = null) : IDisposable
{
    private const int CacheCapacity = 32;
    private const int MaxInFlight = 4;
    private const int MaxResponseBytes = 2 * 1024 * 1024;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private readonly TimeProvider clock = clock ?? TimeProvider.System;
    private readonly object gate = new();
    private readonly Dictionary<(int World, int District), Cached> cache = [];
    private readonly Dictionary<(int World, int District), Flight> pending = [];
    private DateTimeOffset holdUntil;
    private string holdReason = string.Empty;
    private long useOrder;
    private bool disposed;

    public async Task<PaissaDistrictReport> LoadAsync(int worldId, int territoryId, CancellationToken cancellationToken = default)
    {
        if (worldId is <= 0 or > ushort.MaxValue) throw new ArgumentOutOfRangeException(nameof(worldId));
        if (EstateEvidence.DistrictName(territoryId) is null) throw new ArgumentOutOfRangeException(nameof(territoryId));
        cancellationToken.ThrowIfCancellationRequested();
        var key = (World: worldId, District: territoryId);
        Flight flight;
        bool start;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var now = clock.GetUtcNow();
            cache.TryGetValue(key, out var saved);
            if (saved is not null)
            {
                saved.LastUse = ++useOrder;
                if (now < saved.Report.NextCheckAt && (saved.Report.Error is null || saved.Report.NextCheckAt >= holdUntil))
                    return saved.Report;
            }
            if (now < holdUntil)
                return Failure(key, saved, holdReason, holdUntil);
            start = !pending.TryGetValue(key, out var existing);
            if (start)
            {
                if (pending.Count >= MaxInFlight)
                    return Failure(key, saved, "Other district requests are still loading.", now.AddSeconds(5));
                flight = new Flight();
                pending.Add(key, flight);
            }
            else flight = existing!;
            flight.Waiters++;
        }

        if (start) _ = FetchAsync(key, flight);
        try
        {
            return await flight.Completion.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            bool cancelLast;
            lock (gate)
            {
                flight.Waiters--;
                cancelLast = flight.Waiters == 0 && pending.TryGetValue(key, out var current) && current == flight;
                if (cancelLast) pending.Remove(key);
            }
            if (cancelLast) flight.Cancel();
        }
    }

    private async Task FetchAsync((int World, int District) key, Flight flight)
    {
        try
        {
            var result = await ReadAsync(key, flight.Token).ConfigureAwait(false);
            lock (gate)
            {
                if (!pending.TryGetValue(key, out var current) || current != flight)
                {
                    flight.Completion.TrySetCanceled();
                    return;
                }
                cache.TryGetValue(key, out var saved);
                var now = clock.GetUtcNow();
                PaissaDistrictReport report;
                var failures = 0;
                if (result.Plots is not null)
                    report = new(key.World, key.District, now, result.Plots, now + Lifetime);
                else
                {
                    failures = Math.Min((saved?.Failures ?? 0) + 1, 6);
                    var pause = Math.Min(900, (result.GlobalHold ? 60 : 30) * (1 << (failures - 1)));
                    var retry = now.AddSeconds(pause);
                    if (result.RetryAfter > retry) retry = result.RetryAfter.Value;
                    if (result.GlobalHold && retry > holdUntil)
                    {
                        holdUntil = retry;
                        holdReason = result.Error!;
                    }
                    if (holdUntil > retry) retry = holdUntil;
                    report = Failure(key, saved, result.Error!, retry);
                }
                if (saved is null && cache.Count >= CacheCapacity)
                    cache.Remove(cache.MinBy(pair => pair.Value.LastUse).Key);
                cache[key] = new Cached(report, failures, ++useOrder);
                pending.Remove(key);
                flight.Completion.TrySetResult(report);
            }
        }
        catch (OperationCanceledException) when (flight.Token.IsCancellationRequested)
        {
            flight.Completion.TrySetCanceled(flight.Token);
        }
        catch (Exception exception)
        {
            flight.Completion.TrySetException(exception);
        }
        finally
        {
            lock (gate)
                if (pending.TryGetValue(key, out var current) && current == flight) pending.Remove(key);
            flight.Dispose();
        }
    }

    private async Task<FetchResult> ReadAsync((int World, int District) key, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        using var request = new HttpRequestMessage(HttpMethod.Get,
            FormattableString.Invariant($"https://paissadb.zhu.codes/worlds/{key.World}/{key.District}"));
        request.Headers.UserAgent.ParseAdd("AsheRealtor (+https://github.com/maryamaahmed1991/AsheRealtor)");
        request.Headers.Accept.ParseAdd("application/json");
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var header = response.Headers.RetryAfter;
                var after = header?.Date;
                if (header?.Delta is { } delta)
                {
                    var now = clock.GetUtcNow();
                    after = delta < DateTimeOffset.MaxValue - now ? now + delta : DateTimeOffset.MaxValue;
                }
                var limited = response.StatusCode == HttpStatusCode.TooManyRequests;
                var global = limited || (response.StatusCode == HttpStatusCode.ServiceUnavailable && after.HasValue);
                var error = limited ? "PaissaDB is limiting requests." : $"PaissaDB returned HTTP {(int)response.StatusCode}.";
                return new(null, error, global, after);
            }
            await response.Content.LoadIntoBufferAsync(MaxResponseBytes, timeout.Token).ConfigureAwait(false);
            using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            var district = await JsonSerializer.DeserializeAsync<PaissaDistrictResponse>(stream, cancellationToken: timeout.Token).ConfigureAwait(false);
            if (district is null) throw new JsonException("Missing district.");
            return new(district.ReadPlots(key.World, key.District), null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(null, "PaissaDB did not respond in time.");
        }
        catch (HttpRequestException) { return new(null, "Could not read the district from PaissaDB."); }
        catch (IOException) { return new(null, "The PaissaDB response was interrupted."); }
        catch (JsonException) { return new(null, "PaissaDB returned an unreadable district report."); }
    }

    private static PaissaDistrictReport Failure((int World, int District) key, Cached? saved, string error, DateTimeOffset retry) =>
        new(key.World, key.District, saved?.Report.FetchedAt, saved?.Report.Plots ?? [], retry, error);

    public void Dispose()
    {
        Flight[] active;
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            active = pending.Values.ToArray();
            pending.Clear();
            cache.Clear();
        }
        foreach (var flight in active)
        {
            flight.Cancel();
            flight.Completion.TrySetCanceled();
        }
    }

    private sealed record FetchResult(IReadOnlyList<PaissaPlot>? Plots, string? Error,
        bool GlobalHold = false, DateTimeOffset? RetryAfter = null);

    private sealed class Cached(PaissaDistrictReport report, int failures, long lastUse)
    {
        internal PaissaDistrictReport Report { get; } = report;
        internal int Failures { get; } = failures;
        internal long LastUse { get; set; } = lastUse;
    }

    private sealed class Flight : IDisposable
    {
        private readonly CancellationTokenSource stop = new();
        private bool finished;
        internal TaskCompletionSource<PaissaDistrictReport> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal CancellationToken Token { get; }
        internal int Waiters { get; set; }

        internal Flight() => Token = stop.Token;
        internal void Cancel() { lock (stop) { if (!finished) stop.Cancel(); } }
        public void Dispose() { lock (stop) { finished = true; stop.Dispose(); } }
    }
}
