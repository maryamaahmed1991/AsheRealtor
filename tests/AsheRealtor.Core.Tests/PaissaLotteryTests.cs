using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AsheRealtor.Core;

namespace AsheRealtor.Core.Tests;

public sealed class PaissaLotteryTests
{
    private const long Unix = 1_800_000_000;
    private static readonly DateTimeOffset Start = DateTimeOffset.FromUnixTimeSeconds(Unix);
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> reply) : HttpMessageHandler
    {
        public ConcurrentQueue<(HttpMethod Method, string Url, string UserAgent)> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Enqueue((request.Method, request.RequestUri!.AbsoluteUri, request.Headers.UserAgent.ToString()));
            return reply(request, cancellationToken);
        }
    }

    private sealed record Row(int world_id = 79, int district_id = 339, int ward_number = 0, int plot_number = 0,
        int size = 0, long price = 3_000_000, int purchase_system = 3, int? lotto_phase = 1, int? lotto_entries = 0,
        long? lotto_phase_until = Unix + 10, double? last_updated_time = Unix - 60);

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json"),
    };
    private static HttpResponseMessage District(params Row[] plots) => Json(JsonSerializer.Serialize(new { id = 339, open_plots = plots }));

    [Fact]
    public async Task RequestsOnlyTheSelectedDistrictAndFiltersEligibilityBeforeMappingAddresses()
    {
        var clock = new Clock();
        var handler = new Handler((_, _) => Task.FromResult(District(
            new Row(), new Row(plot_number: 30, ward_number: 29, size: 2, purchase_system: 7, lotto_entries: null),
            new Row(plot_number: 2, purchase_system: 2), new Row(plot_number: 3, purchase_system: 5),
            new Row(world_id: 65, plot_number: 4), new Row(district_id: 340, plot_number: 5),
            new Row(ward_number: 30, plot_number: 6), new Row(ward_number: -1), new Row(plot_number: 60),
            new Row(plot_number: 7, size: -1), new Row(plot_number: 8, price: 0), new Row(plot_number: 9, purchase_system: -1))));
        using var http = new HttpClient(handler);
        using var service = new PaissaLotteryService(http, clock);
        var result = await service.LoadAsync(79, 339);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://paissadb.zhu.codes/worlds/79/339", request.Url);
        Assert.Contains("AsheRealtor", request.UserAgent);
        Assert.Equal(Start, result.FetchedAt);
        Assert.Equal(Start.AddMinutes(15), result.NextCheckAt);
        Assert.Null(result.RetryAt);
        Assert.False(result.IsStaleAt(Start));
        Assert.Collection(result.Plots, first =>
        {
            Assert.Equal((1, 1, false, false, PropertyKind.Small), (first.Ward, first.Plot, first.IsSubdivision, first.IndividualEligible, first.Kind));
            Assert.Equal(0, first.EntryCount);
            Assert.Equal(3_000_000, first.PriceGil);
        }, second =>
        {
            Assert.Equal((30, 31, true, true, PropertyKind.Large), (second.Ward, second.Plot, second.IsSubdivision, second.IndividualEligible, second.Kind));
            Assert.Null(second.EntryCount);
        });
    }

    [Fact]
    public async Task WindowsExpireEvenOnACacheHitAndUnknownPhasesAndCountsStayUnknown()
    {
        var clock = new Clock();
        var handler = new Handler((_, _) => Task.FromResult(District(
            new Row(), new Row(plot_number: 1, lotto_phase: 2), new Row(plot_number: 2, lotto_phase: 3),
            new Row(plot_number: 3, lotto_phase: null, lotto_entries: -1, lotto_phase_until: null),
            new Row(plot_number: 4, lotto_phase_until: null), new Row(plot_number: 5, last_updated_time: Unix + 40),
            new Row(plot_number: 6, lotto_phase: 9), new Row(plot_number: 7, last_updated_time: Unix - 604800),
            new Row(plot_number: 8, lotto_phase_until: long.MaxValue))));
        using var http = new HttpClient(handler);
        using var service = new PaissaLotteryService(http, clock);
        var report = await service.LoadAsync(79, 339);
        Assert.Equal(new[] { 1, 8 }, report.Plots.Where(plot => plot.IsOpenForEntryAt(Start)).Select(plot => plot.Plot));
        var unknown = report.Plots.Single(plot => plot.Plot == 4);
        Assert.Null(unknown.Phase);
        Assert.Null(unknown.EntryCount);
        Assert.Null(unknown.EntryDeadline);
        clock.Now = Start.AddSeconds(10);
        var hit = await service.LoadAsync(79, 339);
        Assert.Same(report, hit);
        Assert.DoesNotContain(hit.Plots, plot => plot.IsOpenForEntryAt(clock.Now));
        Assert.False(hit.IsStaleAt(clock.Now));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task LatestObservationWinsEvenWhenThePlotStopsAcceptingFcBids()
    {
        var handler = new Handler((_, _) => Task.FromResult(District(
            new Row(), new Row(lotto_phase: 2, last_updated_time: Unix - 2),
            new Row(plot_number: 1, purchase_system: 5, last_updated_time: Unix - 1),
            new Row(plot_number: 1), new Row(plot_number: 2),
            new Row(plot_number: 2, lotto_phase: 3, last_updated_time: null))));
        using var http = new HttpClient(handler);
        using var service = new PaissaLotteryService(http, new Clock());
        var report = await service.LoadAsync(79, 339);
        Assert.Equal(2, report.Plots.Count);
        Assert.Equal(2, report.Plots.Single(plot => plot.Plot == 1).Phase);
        Assert.Equal(3, Assert.Single(report.Plots, plot => plot.IsOpenForEntryAt(Start)).Plot);
    }

    [Fact]
    public async Task FailuresRetainTheLastReportAndBackOffUntilRecoveryOrAnAuthoritativeEmptyList()
    {
        var clock = new Clock();
        var count = 0;
        var handler = new Handler((_, _) => Task.FromResult((++count) switch
        {
            1 => District(new Row()),
            2 => new HttpResponseMessage(HttpStatusCode.BadGateway),
            3 => Json("{\"id\":340,\"open_plots\":[]}"),
            4 => Json("{\"id\":339}"),
            _ => District(),
        }));
        using var http = new HttpClient(handler);
        using var service = new PaissaLotteryService(http, clock);
        var first = await service.LoadAsync(79, 339);
        clock.Now = first.NextCheckAt;
        Assert.True(first.IsStaleAt(clock.Now));
        var stale = await service.LoadAsync(79, 339);
        Assert.Contains("502", stale.Error);
        Assert.Equal(first.FetchedAt, stale.FetchedAt);
        Assert.Same(first.Plots, stale.Plots);
        Assert.True(stale.IsStaleAt(clock.Now));
        Assert.Equal(clock.Now.AddSeconds(30), stale.RetryAt);
        Assert.Same(stale, await service.LoadAsync(79, 339));
        clock.Now = stale.NextCheckAt;
        var wrong = await service.LoadAsync(79, 339);
        Assert.Equal(clock.Now.AddSeconds(60), wrong.RetryAt);
        Assert.Single(wrong.Plots);
        clock.Now = wrong.NextCheckAt;
        var incomplete = await service.LoadAsync(79, 339);
        Assert.Equal(clock.Now.AddSeconds(120), incomplete.RetryAt);
        clock.Now = incomplete.NextCheckAt;
        var recovered = await service.LoadAsync(79, 339);
        Assert.Null(recovered.Error);
        Assert.Equal(clock.Now, recovered.FetchedAt);
        Assert.Empty(recovered.Plots);
        Assert.Equal(5, handler.Requests.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetryAfterIsRespectedAcrossWorlds(bool useHttpDate)
    {
        var clock = new Clock();
        var until = Start.AddHours(1);
        var count = 0;
        var handler = new Handler((_, _) =>
        {
            if (count++ > 0) return Task.FromResult(District());
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = useHttpDate ? new RetryConditionHeaderValue(until) : new RetryConditionHeaderValue(until - Start);
            return Task.FromResult(response);
        });
        using var http = new HttpClient(handler);
        using var service = new PaissaLotteryService(http, clock);
        var limited = await service.LoadAsync(79, 339);
        Assert.Equal(until, limited.RetryAt);
        clock.Now = until.AddTicks(-1);
        var other = await service.LoadAsync(66, 339);
        Assert.Equal(until, other.RetryAt);
        Assert.Null(other.FetchedAt);
        Assert.Empty(other.Plots);
        Assert.Single(handler.Requests);
        clock.Now = until;
        Assert.Null((await service.LoadAsync(66, 339)).Error);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task CallersShareOneFetchAndOneCanceledWaiterDoesNotDiscardAnotherWaitersResult()
    {
        var completed = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new Handler((_, ct) => completed.Task.WaitAsync(ct));
        using var http = new HttpClient(handler);
        using var service = new PaissaLotteryService(http, new Clock());
        using var caller = new CancellationTokenSource();
        var first = service.LoadAsync(79, 339, caller.Token);
        var second = service.LoadAsync(79, 339);
        caller.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        completed.SetResult(District(new Row()));
        Assert.Single((await second).Plots);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task CancelingLastWaiterOrDisposingStopsOutstandingHttp()
    {
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new Handler(async (_, ct) =>
        {
            try { await Task.Delay(Timeout.InfiniteTimeSpan, ct); }
            finally { canceled.TrySetResult(); }
            return District();
        });
        using var http = new HttpClient(handler);
        using var service = new PaissaLotteryService(http, new Clock());
        using var caller = new CancellationTokenSource();
        var first = service.LoadAsync(79, 339, caller.Token);
        caller.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(3));
        var second = service.LoadAsync(79, 339);
        service.Dispose();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => service.LoadAsync(79, 339));
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task InvalidScopeMakesNoRequestAndCacheEvictsLeastRecentlyReadDistricts()
    {
        var handler = new Handler((_, _) => Task.FromResult(District()));
        using var http = new HttpClient(handler);
        using var service = new PaissaLotteryService(http, new Clock());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.LoadAsync(0, 339));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.LoadAsync(79, 0));
        Assert.Empty(handler.Requests);
        for (var world = 1; world <= 32; world++) await service.LoadAsync(world, 339);
        await service.LoadAsync(1, 339);
        await service.LoadAsync(33, 339);
        await service.LoadAsync(1, 339);
        Assert.Equal(33, handler.Requests.Count);
        await service.LoadAsync(2, 339);
        Assert.Equal(34, handler.Requests.Count);
    }

    [Theory]
    [InlineData("network")]
    [InlineData("timeout")]
    [InlineData("oversize")]
    public async Task UnavailableOrOversizedResponsesReturnAnUnknownReportWithACooldown(string failure)
    {
        var handler = new Handler((_, _) => failure switch
        {
            "network" => Task.FromException<HttpResponseMessage>(new HttpRequestException("Offline")),
            "timeout" => Task.FromException<HttpResponseMessage>(new TaskCanceledException("Timed out")),
            _ => Task.FromResult(Json(new string(' ', 2 * 1024 * 1024 + 1))),
        });
        using var http = new HttpClient(handler);
        using var service = new PaissaLotteryService(http, new Clock());
        var report = await service.LoadAsync(79, 339);
        Assert.Null(report.FetchedAt);
        Assert.NotNull(report.Error);
        Assert.Equal(Start.AddSeconds(30), report.RetryAt);
        Assert.Same(report, await service.LoadAsync(79, 339));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task TooManyConcurrentSelectionsReturnSoonRetryableStatusWithoutIssuingMoreHttp()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new Handler(async (_, ct) =>
        {
            await release.Task.WaitAsync(ct);
            return District();
        });
        using var http = new HttpClient(handler);
        using var service = new PaissaLotteryService(http, new Clock());
        var pending = Enumerable.Range(1, 4).Select(world => service.LoadAsync(world, 339)).ToArray();
        var busy = await service.LoadAsync(5, 339);
        Assert.Equal(Start.AddSeconds(5), busy.RetryAt);
        Assert.Equal(4, handler.Requests.Count);
        release.SetResult();
        var reports = await Task.WhenAll(pending);
        Assert.All(reports, report => Assert.Null(report.Error));
    }
}
