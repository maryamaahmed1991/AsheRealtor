using AsheRealtor.Core;

namespace AsheRealtor.Core.Tests;

public sealed class CatalogueTests
{
    [Fact]
    public void SampleAddressesAndTermsMatchTheListingType()
    {
        Assert.Equal(DemoCatalogue.Listings.Count, DemoCatalogue.Listings.DistinctBy(listing => listing.Id).Count());
        foreach (var listing in DemoCatalogue.Listings)
        {
            Assert.StartsWith("demo-", listing.Id);
            Assert.InRange(listing.Ward, 1, 30);
            Assert.Contains(listing.TerritoryId, new[] { 339, 340, 341, 641, 979 });
            Assert.True(listing.PriceGil > 0);
            Assert.False(string.IsNullOrWhiteSpace(listing.Title));
            Assert.False(string.IsNullOrWhiteSpace(listing.Summary));
            if (listing.Mode == ListingMode.Buy)
            {
                Assert.NotEqual(PropertyKind.Apartment, listing.Kind);
                Assert.Null(listing.RentalDays);
                Assert.True(listing.BuyNowGil is null || listing.BuyNowGil > listing.PriceGil);
            }
            else
            {
                Assert.Null(listing.BuyNowGil);
                Assert.True(listing.RentalDays > 0);
            }
            if (listing.Kind == PropertyKind.Apartment)
            {
                Assert.Null(listing.Plot);
                Assert.True(listing.ApartmentNumber > 0);
                Assert.Contains("Apartment", listing.Address);
            }
            else
            {
                Assert.Null(listing.ApartmentNumber);
                Assert.NotNull(listing.Plot);
                Assert.InRange(listing.Plot.Value, listing.IsSubdivision ? 31 : 1, listing.IsSubdivision ? 60 : 30);
            }
        }
    }

    [Theory]
    [InlineData(ListingMode.Buy)]
    [InlineData(ListingMode.Rent)]
    public void DefaultWorldOffersBothModesInEachDistrict(ListingMode mode)
    {
        var listings = DemoCatalogue.Search(new(mode, DemoCatalogue.DefaultWorld));
        Assert.Equal(new[] { 339, 340, 341, 641, 979 }, listings.Select(listing => listing.TerritoryId).Distinct().Order());
        Assert.True(listings.Where(listing => listing.TerritoryId == 339 && !listing.IsSubdivision && listing.Plot.HasValue)
            .Select(listing => listing.Plot).Distinct().Count() >= 2);
        Assert.All(listings, listing => Assert.Equal(mode, listing.Mode));
    }

    [Fact]
    public void WorldDistrictDivisionWardAndKindsIntersect()
    {
        var example = DemoCatalogue.Listings.First(listing => listing.Plot.HasValue && listing.IsSubdivision);
        var kinds = new HashSet<PropertyKind> { example.Kind, PropertyKind.Apartment };
        var results = DemoCatalogue.Search(new(example.Mode, example.World.ToLowerInvariant(), example.TerritoryId,
            kinds, Subdivision: true, Ward: example.Ward));
        Assert.Contains(example, results);
        Assert.All(results, listing =>
        {
            Assert.Equal(example.World, listing.World);
            Assert.Equal(example.TerritoryId, listing.TerritoryId);
            Assert.Equal(example.Ward, listing.Ward);
            Assert.True(listing.IsSubdivision);
            Assert.Contains(listing.Kind, kinds);
        });
    }

    [Fact]
    public void EmptyTypesMeansAllWhileMultipleTypesAreInclusive()
    {
        var filter = new CatalogueFilter(ListingMode.Rent);
        var all = DemoCatalogue.Search(filter);
        Assert.Equal(all.ToArray(), DemoCatalogue.Search(filter with { Kinds = new HashSet<PropertyKind>() }));
        var kinds = new HashSet<PropertyKind> { PropertyKind.Small, PropertyKind.Apartment };
        var chosen = DemoCatalogue.Search(filter with { Kinds = kinds });
        Assert.Equal(all.Where(listing => kinds.Contains(listing.Kind)), chosen);
        Assert.Equal(kinds.Count, chosen.Select(listing => listing.Kind).Distinct().Count());
    }

    [Fact]
    public void SearchUnderstandsAddressShorthandAndWordsAcrossFields()
    {
        var example = DemoCatalogue.Listings.First(listing => listing.Plot.HasValue);
        var words = $" W{example.Ward}   p{example.Plot}  {example.Title.Split(' ')[0].ToUpperInvariant()}";
        Assert.Contains(example, DemoCatalogue.Search(new(example.Mode, Search: words)));
        Assert.Empty(DemoCatalogue.Search(new(Search: "absolutelynomatchinglisting")));
    }

    [Theory]
    [InlineData("Ward 8, Plot 1")]
    [InlineData("W8 P1")]
    public void AddressSearchMatchesTheWholeNumber(string query)
    {
        var results = DemoCatalogue.Search(new(World: DemoCatalogue.DefaultWorld, TerritoryId: 339, Search: query));
        var exact = Assert.Single(results);
        Assert.Equal(8, exact.Ward);
        Assert.Equal(1, exact.Plot);
        var apartment = Assert.Single(DemoCatalogue.Search(new(ListingMode.Rent, DemoCatalogue.DefaultWorld, 339, Search: "apt 14 W8")));
        Assert.Equal(14, apartment.ApartmentNumber);
    }

    [Fact]
    public void SelectionSurvivesReorderingAndFallsBackWhenFilteredOut()
    {
        var all = DemoCatalogue.Search(new());
        var selected = all[1];
        var sorted = DemoCatalogue.Search(new(Sort: ListingSort.PriceHighToLow));
        Assert.Equal(selected, DemoCatalogue.ResolveSelection(sorted, selected.Id));
        var rent = DemoCatalogue.Search(new(ListingMode.Rent, Sort: ListingSort.PriceLowToHigh));
        Assert.Equal(rent[0], DemoCatalogue.ResolveSelection(rent, selected.Id));
        Assert.Equal(rent[0], DemoCatalogue.ResolveSelection(rent, null));
        Assert.Null(DemoCatalogue.ResolveSelection([], selected.Id));
    }

    [Fact]
    public void PriceSortFollowsTheCurrentBidDisplayedOnTheCard()
    {
        var filter = new CatalogueFilter(ListingMode.Buy, "Cactuar", 339, Sort: ListingSort.PriceLowToHigh, Subdivision: false);
        var cottage = DemoCatalogue.Search(filter)[0];
        var priceAfterBid = DemoCatalogue.Search(filter).Max(row => row.PriceGil) + 1;
        long CurrentPrice(PropertyListing row) => row.Id == cottage.Id ? priceAfterBid : row.PriceGil;

        Assert.Equal(cottage, DemoCatalogue.Search(filter, CurrentPrice)[^1]);
        Assert.Equal(cottage, DemoCatalogue.Search(filter with { Sort = ListingSort.PriceHighToLow }, CurrentPrice)[0]);
    }

    [Fact]
    public void PriceSortUsesNumericalGilRatherThanFormattedStrings()
    {
        var filter = new CatalogueFilter(ListingMode.Rent, DemoCatalogue.DefaultWorld);
        var prices = DemoCatalogue.Search(filter).Select(listing => listing.PriceGil).ToArray();
        Assert.Equal(prices.Order(), DemoCatalogue.Search(filter with { Sort = ListingSort.PriceLowToHigh }).Select(listing => listing.PriceGil));
        Assert.Equal(prices.OrderDescending(), DemoCatalogue.Search(filter with { Sort = ListingSort.PriceHighToLow }).Select(listing => listing.PriceGil));
    }
}
