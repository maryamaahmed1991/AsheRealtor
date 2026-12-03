using AsheRealtor.Core;

namespace AsheRealtor.Core.Tests;

public sealed class ListingAuctionTests
{
    private const string Hall = "demo-tideglass";
    private const string Cottage = "demo-pearl-diver";
    private static readonly DateTimeOffset Start = new(2026, 12, 3, 22, 0, 0, TimeSpan.Zero);
    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Current { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Current;
    }

    [Fact]
    public void SessionInitiallySeedsEveryBuyListingOnlyAndKeepsEventsChronological()
    {
        var sales = new ListingAuctions(new TestClock(Start));
        var rerun = new ListingAuctions(new TestClock(Start));
        var deadlines = new HashSet<DateTimeOffset>();
        foreach (var row in DemoCatalogue.Listings)
        {
            if (row.Mode == ListingMode.Rent)
            {
                Assert.Throws<KeyNotFoundException>(() => sales.GetAuction(row.Id));
                continue;
            }
            var sale = sales.GetAuction(row.Id);
            var summary = sales.Summary(row.Id);
            Assert.True(summary.IsOpen);
            Assert.Equal(sale.History.Count, summary.BidCount);
            Assert.Equal(sale.HighestBid?.Amount ?? row.PriceGil, summary.PriceGil);
            Assert.Equal(rerun.Summary(row.Id), summary);
            Assert.Equal(rerun.GetAuction(row.Id).History.ToArray(), sale.History);
            var lastAmount = row.PriceGil - 1;
            var lastTime = sale.OpensAt;
            foreach (var bid in sale.History)
            {
                Assert.InRange(bid.PlacedAt, lastTime, Start);
                Assert.True(bid.Amount > lastAmount);
                Assert.True(row.BuyNowGil is null || bid.Amount < row.BuyNowGil);
                lastTime = bid.PlacedAt;
                lastAmount = bid.Amount;
            }
            deadlines.Add(summary.EndsAt);
        }
        Assert.Equal(DemoCatalogue.Listings.Count(row => row.Mode == ListingMode.Buy), deadlines.Count);
        Assert.Equal(4, sales.Summary(Hall).BidCount);
        Assert.Equal(0, sales.Summary(Cottage).BidCount);
        Assert.Equal(0, sales.Revision);
        Assert.Empty(new Auction(1, 10, Start, Start.AddHours(1)).History);
    }

    [Fact]
    public void EveryAcceptedActionIsTimestampedAndOlderSnapshotsRemainUnchanged()
    {
        var clock = new TestClock(Start);
        var sales = new ListingAuctions(clock);
        var first = sales.GetAuction(Cottage);
        var stillOpen = sales.GetAuction(Hall);
        clock.Current = Start.AddSeconds(10);
        sales.PlaceBid(Cottage, ListingAuctions.Rowan, first.OpeningBid);
        var beforeBuyNow = sales.GetAuction(Cottage);
        Assert.Equal(new AuctionBid(ListingAuctions.Rowan, first.OpeningBid, clock.Current), Assert.Single(beforeBuyNow.History));
        clock.Current = Start.AddMinutes(2);
        sales.BuyNow(Cottage, ListingAuctions.Wren);

        var sale = sales.GetAuction(Cottage);
        var summary = sales.Summary(Cottage);
        Assert.Equal(2, sales.Revision);
        Assert.Empty(first.History);
        Assert.Single(beforeBuyNow.History);
        Assert.Equal(2, sale.History.Count);
        Assert.Equal(beforeBuyNow.History[0], sale.History[0]);
        Assert.Equal(new AuctionBid(ListingAuctions.Wren, first.BuyNowPrice!.Value, clock.Current, true), sale.SelectedBid);
        Assert.Equal(sale.SelectedBid, sale.History[^1]);
        Assert.Equal(AuctionListingState.BoughtNow, summary.State);
        Assert.Equal(sale.BuyNowPrice, summary.PriceGil);
        Assert.Equal(TimeSpan.Zero, summary.Remaining);
        Assert.Equal(clock.Current, summary.EndsAt);
        Assert.False(summary.IsOpen);
        Assert.Same(stillOpen, sales.GetAuction(Hall));
    }

    [Fact]
    public void TickExpiresUnvisitedAuctionsRightAtDeadlineAndLeavesOtherMapMarkersOpen()
    {
        var clock = new TestClock(Start);
        var sales = new ListingAuctions(clock);
        var id = "demo-gull-and-ink";
        var sold = sales.GetAuction(id);
        var featured = sales.GetAuction(Hall);
        clock.Current = sold.EndsAt.AddMilliseconds(-10);
        sales.Tick();
        Assert.Equal("00:00:01", sales.Summary(id).Countdown);
        clock.Current = sold.EndsAt;
        sales.Tick();
        Assert.Equal(AuctionListingState.Won, sales.Summary(id).State);
        Assert.Equal("Ended", sales.Summary(id).Countdown);
        Assert.Equal(sold.HighestBid, sales.GetAuction(id).SelectedBid);
        Assert.False(sales.Summary(id).IsOpen);
        Assert.True(sales.Summary(Hall).IsOpen);
        Assert.Equal(featured.EndsAt, sales.Summary(Hall).EndsAt);
        var revision = sales.Revision;
        sales.Tick();
        Assert.Equal(revision, sales.Revision);

        clock.Current = sales.GetAuction(Cottage).EndsAt.AddDays(10);
        sales.Tick();
        Assert.Equal(AuctionListingState.NoBids, sales.Summary(Cottage).State);
        Assert.Equal(sales.GetAuction(Cottage).EndsAt, sales.GetAuction(Cottage).ClosedAt);
        Assert.All(DemoCatalogue.Listings.Where(row => row.Mode == ListingMode.Buy), row => Assert.False(sales.Summary(row.Id).IsOpen));
    }

    [Fact]
    public void ActionRechecksTheDeadlineEvenBetweenRenderFrames()
    {
        var clock = new TestClock(Start);
        var sales = new ListingAuctions(clock);
        clock.Current = sales.Summary(Cottage).EndsAt;
        Assert.Throws<InvalidOperationException>(() => sales.PlaceBid(Cottage, ListingAuctions.Rowan, 8_000_000));
        Assert.Throws<InvalidOperationException>(() => sales.BuyNow(Cottage, ListingAuctions.Rowan));
        Assert.Empty(sales.GetAuction(Cottage).History);
        Assert.Equal(AuctionListingState.NoBids, sales.Summary(Cottage).State);
    }

    [Fact]
    public void EqualBidsAndStaleClockReadingsCannotChangeAcceptedHistory()
    {
        var clock = new TestClock(Start);
        var sales = new ListingAuctions(clock);
        clock.Current = Start.AddSeconds(12);
        sales.PlaceBid(Cottage, ListingAuctions.Rowan, 8_000_000);
        var accepted = sales.GetAuction(Cottage);
        clock.Current = Start.AddSeconds(-10);
        Assert.Throws<ArgumentOutOfRangeException>(() => sales.PlaceBid(Cottage, ListingAuctions.Wren, 8_000_000));
        Assert.Equal(1, sales.Revision);
        Assert.Same(accepted, sales.GetAuction(Cottage));
        sales.PlaceBid(Cottage, ListingAuctions.Wren, 8_100_000);
        Assert.Equal(Start.AddSeconds(12), sales.GetAuction(Cottage).HighestBid!.PlacedAt);
        Assert.Equal(2, sales.GetAuction(Cottage).History.Count);
    }
}
