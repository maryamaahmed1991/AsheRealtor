using AsheRealtor.Core;
using Xunit;

namespace AsheRealtor.Core.Tests;

public sealed class AuctionTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = Start.AddHours(2);
    private const ulong Seller = 10, FirstBidder = 11, SecondBidder = 12;

    [Fact]
    public void HighestBidIsSelectedAtDeadlineAndCloseIsIdempotent()
    {
        var opening = NewAuction();
        var first = opening.PlaceBid(FirstBidder, 100, Start);
        var last = first.PlaceBid(SecondBidder, 101, End.AddTicks(-1));

        Assert.Null(opening.HighestBid);
        Assert.Null(last.SelectedBid);
        Assert.True(last.IsAcceptingBidsAt(End.AddTicks(-1)));
        Assert.False(last.IsAcceptingBidsAt(End));
        Assert.Throws<InvalidOperationException>(() => last.Close(End.AddTicks(-1)));
        var closed = last.Close(End);
        Assert.Equal(End, closed.ClosedAt);
        Assert.Equal(new AuctionBid(SecondBidder, 101, End.AddTicks(-1)), closed.SelectedBid);
        Assert.Equal(closed, last.Close(End.AddDays(1)));
        Assert.Same(closed, closed.Close(End.AddDays(1)));
    }

    [Fact]
    public void NoBidAuctionEndsWithoutSelectingAnyone()
    {
        var closed = NewAuction().Close(End);
        Assert.Equal(End, closed.ClosedAt);
        Assert.Null(closed.SelectedBid);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(99)]
    public void FirstBidMustMeetOpeningPrice(long amount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewAuction().PlaceBid(FirstBidder, amount, Start));

    [Fact]
    public void OutbiddingRequiresAStrictIncreaseIncludingAtLargestAmount()
    {
        var auction = NewAuction().PlaceBid(FirstBidder, long.MaxValue, Start);
        Assert.Throws<ArgumentOutOfRangeException>(() => auction.PlaceBid(SecondBidder, long.MaxValue, Start));
        Assert.Throws<ArgumentOutOfRangeException>(() => auction.PlaceBid(SecondBidder, long.MaxValue - 1, Start));
        Assert.Equal(FirstBidder, auction.Close(End).SelectedBid!.BidderId);
    }

    [Fact]
    public void BothBidActionsExcludeSellerAndUnknownCharacter()
    {
        var auction = NewAuction(300);
        Assert.Throws<InvalidOperationException>(() => auction.PlaceBid(Seller, 100, Start));
        Assert.Throws<InvalidOperationException>(() => auction.BuyNow(Seller, Start));
        Assert.Throws<ArgumentOutOfRangeException>(() => auction.PlaceBid(0, 100, Start));
        Assert.Throws<ArgumentOutOfRangeException>(() => auction.BuyNow(0, Start));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(120)]
    [InlineData(121)]
    public void BothBidActionsRespectTheEntryWindow(int minutesAfterOpening)
    {
        var auction = NewAuction(300);
        var now = Start.AddMinutes(minutesAfterOpening);
        Assert.Throws<InvalidOperationException>(() => auction.PlaceBid(FirstBidder, 100, now));
        Assert.Throws<InvalidOperationException>(() => auction.BuyNow(FirstBidder, now));
    }

    [Fact]
    public void BuyNowReplacesLeadingBidAtTheListedPriceAndEndsBidding()
    {
        var now = Start.AddMinutes(3);
        var highest = NewAuction(300).PlaceBid(FirstBidder, 150, Start);
        var closed = highest.BuyNow(SecondBidder, now);
        Assert.Equal(new AuctionBid(SecondBidder, 300, now, IsBuyNow: true), closed.SelectedBid);
        Assert.Equal(now, closed.ClosedAt);
        Assert.False(closed.IsAcceptingBidsAt(now));
        Assert.Throws<InvalidOperationException>(() => closed.PlaceBid(FirstBidder, 200, now));
        Assert.Throws<InvalidOperationException>(() => closed.BuyNow(FirstBidder, now));
        Assert.Same(closed, closed.Close(End));
    }

    [Fact]
    public void OrdinaryBidCannotAccidentallyTriggerBuyNow()
    {
        var auction = NewAuction(300);
        Assert.Throws<ArgumentOutOfRangeException>(() => auction.PlaceBid(FirstBidder, 300, Start));
        Assert.Throws<ArgumentOutOfRangeException>(() => auction.PlaceBid(FirstBidder, 301, Start));
        Assert.Null(auction.HighestBid);
        Assert.Throws<InvalidOperationException>(() => NewAuction().BuyNow(FirstBidder, Start));
    }

    [Fact]
    public void StaleTimestampsCannotOvertakeNewerBids()
    {
        var now = Start.AddMinutes(10);
        var auction = NewAuction(300).PlaceBid(FirstBidder, 100, now);
        Assert.Throws<InvalidOperationException>(() => auction.PlaceBid(SecondBidder, 200, now.AddTicks(-1)));
        Assert.Throws<InvalidOperationException>(() => auction.BuyNow(SecondBidder, now.AddTicks(-1)));
        Assert.Equal(SecondBidder, auction.PlaceBid(SecondBidder, 200, now).HighestBid!.BidderId);
    }

    [Fact]
    public void InvalidTermsCannotOpenAnAuction()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Auction(0, 100, Start, End));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Auction(Seller, 0, Start, End));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Auction(Seller, -1, Start, End));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Auction(Seller, 100, End, End));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Auction(Seller, 100, End, Start));
        Assert.Throws<ArgumentOutOfRangeException>(() => NewAuction(99));
        Assert.Throws<ArgumentOutOfRangeException>(() => NewAuction(100));
    }

    private static Auction NewAuction(long? buyNowPrice = null) => new(Seller, 100, Start, End, buyNowPrice);
}
