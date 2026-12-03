using AsheRealtor.Core;

namespace AsheRealtor.Core.Tests;

public sealed class LotterySearchTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddDays(100);
    private static PaissaPlot Plot(int ward, int plot, PropertyKind kind, long price) =>
        new(ward, plot, kind, price, true, 0, 1, Now.AddDays(1), Now.AddMinutes(-10));

    [Fact]
    public void SearchCombinesExactAddressDivisionAndMultipleKinds()
    {
        var target = Plot(8, 1, PropertyKind.Large, 45_000_000);
        PaissaPlot[] plots = [target, target with { Plot = 10 }, target with { Ward = 18 },
            target with { Plot = 31 }, target with { Kind = PropertyKind.Small }];
        var filter = new CatalogueFilter(World: "Cactuar", TerritoryId: 339,
            Kinds: new HashSet<PropertyKind> { PropertyKind.Medium, PropertyKind.Large },
            Search: "Cactuar Mist Ward 8, P1", Subdivision: false);
        Assert.Equal(target, Assert.Single(LotterySearch.Find(plots, filter, Now)));
        Assert.Equal(31, Assert.Single(LotterySearch.Find(plots, filter with { Search = "subdivision", Subdivision = true }, Now)).Plot);
    }

    [Fact]
    public void EntryDeadlineExpiresOnTheCachedReport()
    {
        var plot = Plot(2, 17, PropertyKind.Medium, 18_000_000);
        PaissaPlot[] plots = [plot, plot with { Phase = 2 }, plot with { Phase = 3 },
            plot with { Phase = null }, plot with { EntryDeadline = null }];
        var selected = new CatalogueFilter(World: "Cactuar", TerritoryId: 339);
        Assert.Equal(plot, Assert.Single(LotterySearch.Find(plots, selected, Now)));
        Assert.Empty(LotterySearch.Find(plots, selected, plot.EntryDeadline!.Value));
    }

    [Fact]
    public void EqualPricedPlotsSortByGameAddress()
    {
        var a = Plot(1, 31, PropertyKind.Large, 45_000_000);
        var b = Plot(1, 32, PropertyKind.Small, 3_000_000);
        var c = b with { Ward = 2 };
        PaissaPlot[] plots = [c, b, a];
        var filter = new CatalogueFilter(World: "Cactuar", TerritoryId: 339, Subdivision: true);
        Assert.Equal(new[] { a, b, c }, LotterySearch.Find(plots, filter, Now));
        Assert.Equal(new[] { b, c, a }, LotterySearch.Find(plots, filter with { Sort = ListingSort.PriceLowToHigh }, Now));
        Assert.Equal(new[] { a, b, c }, LotterySearch.Find(plots, filter with { Sort = ListingSort.PriceHighToLow }, Now));
    }
}
