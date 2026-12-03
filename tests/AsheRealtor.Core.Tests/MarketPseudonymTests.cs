using AsheRealtor.Core;

namespace AsheRealtor.Core.Tests;

public sealed class MarketPseudonymTests
{
    [Theory]
    [InlineData("  Blue Wren  ", "Blue Wren")]
    [InlineData("Cre\u0300me", "Crème")]
    [InlineData("紫陽花", "紫陽花")]
    [InlineData("L’Azur-4.2", "L’Azur-4.2")]
    public void AcceptedNamesKeepTheirSpelling(string input, string expected)
    {
        Assert.True(MarketPseudonym.TryRead(input, out var name));
        Assert.Equal(expected, name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("...")]
    [InlineData("Sky\nBlue")]
    [InlineData("Sky\u202eBlue")]
    [InlineData("Sky##Blue")]
    public void RejectsEmptyAndNonDisplayNames(string? input)
    {
        Assert.False(MarketPseudonym.TryRead(input, out var name));
        Assert.Empty(name);
    }

    [Fact]
    public void LengthCountsDisplayedCharacters()
    {
        var maximum = string.Concat(Enumerable.Repeat("e\u0301", 32));
        Assert.True(MarketPseudonym.TryRead(maximum, out var result));
        Assert.Equal(new string('é', 32), result);
        Assert.False(MarketPseudonym.TryRead(maximum + "é", out _));
    }

    [Fact]
    public void LocalBidsAndBuyNowResolveToChosenAlias()
    {
        var sales = new ListingAuctions();
        const string id = "demo-tideglass";
        var sale = sales.GetAuction(id);
        Assert.DoesNotContain(sale.History, bid => bid.BidderId == ListingAuctions.LocalBidder);
        sales.PlaceBid(id, ListingAuctions.LocalBidder, sale.HighestBid!.Amount + 1);
        sales.BuyNow(id, ListingAuctions.LocalBidder);
        var closed = sales.GetAuction(id);
        Assert.Equal("Blue Wren", ListingAuctions.BidderName(closed.SelectedBid!.BidderId, "Blue Wren"));
        Assert.Equal("Blue Wren", ListingAuctions.BidderName(closed.History[^2].BidderId, "Blue Wren"));
        Assert.NotEqual("Blue Wren", ListingAuctions.BidderName(closed.History[0].BidderId, "Blue Wren"));
    }
}
