using AsheRealtor.Core;
using Xunit;

namespace AsheRealtor.Core.Tests;

public class DraftPricesTests
{
    [Theory]
    [InlineData(" 500 ", "", 500L, null)]
    [InlineData("3000000000", "4100000000", 3000000000L, 4100000000L)]
    public void ReadsWholeGilAndOptionalBuyNow(string opening, string buyNow, long expected, long? fixedPrice)
    {
        Assert.True(DraftPrices.TryRead(opening, buyNow, out var prices, out _));
        Assert.Equal(new DraftPrices(expected, fixedPrice), prices);
    }

    [Theory]
    [InlineData("0", "")]
    [InlineData("1.1", "")]
    [InlineData("10", "9")]
    [InlineData("10", "10")]
    [InlineData("10", "-5")]
    [InlineData("9223372036854775808", "")]
    public void RejectsInvalidPrices(string opening, string buyNow)
    {
        Assert.False(DraftPrices.TryRead(opening, buyNow, out _, out var feedback));
        Assert.NotEmpty(feedback);
    }
}
