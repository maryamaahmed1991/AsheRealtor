using AsheRealtor.Core;
using System.Text.Json;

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
            Assert.Contains(listing.TerritoryId, new[] { 339, 340, 341, 641, 979 });
            Assert.True(listing.PriceGil > 0);
            Assert.False(string.IsNullOrWhiteSpace(listing.Title));
            Assert.False(string.IsNullOrWhiteSpace(listing.Summary));
            if (listing.Mode == ListingMode.Buy)
            {
                var owner = Assert.IsType<OwnerListing>(listing);
                Assert.NotEqual(PropertyKind.Apartment, owner.Kind);
                Assert.Null(owner.RentalDays);
                Assert.True(owner.BuyNowGil is null || owner.BuyNowGil > owner.PriceGil);
                Assert.Equal($"{owner.World} · {owner.District}", owner.Address);
                continue;
            }

            var rental = Assert.IsType<RentalListing>(listing);
            Assert.Null(rental.BuyNowGil);
            Assert.True(rental.RentalDays > 0);
            Assert.InRange(rental.Ward, 1, 30);
            if (rental.Kind == PropertyKind.Apartment)
            {
                Assert.Null(rental.Plot);
                Assert.True(rental.ApartmentNumber > 0);
                Assert.Contains("Apartment", rental.Address);
            }
            else
            {
                Assert.Null(rental.ApartmentNumber);
                Assert.NotNull(rental.Plot);
                Assert.InRange(rental.Plot.Value, rental.IsSubdivision ? 31 : 1, rental.IsSubdivision ? 60 : 30);
                Assert.Contains($"Ward {rental.Ward}, Plot {rental.Plot}", rental.Address);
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
        var mist = listings.Where(listing => listing.TerritoryId == 339);
        Assert.True(mist.Select(listing => listing.Kind).Distinct().Count() >= 2);
        if (mode == ListingMode.Rent)
            Assert.True(mist.OfType<RentalListing>().Where(listing => !listing.IsSubdivision && listing.Plot.HasValue)
                .Select(listing => listing.Plot).Distinct().Count() >= 2);
        Assert.All(listings, listing => Assert.Equal(mode, listing.Mode));
    }

    [Fact]
    public void WorldDistrictDivisionWardAndKindsIntersect()
    {
        var example = DemoCatalogue.Listings.OfType<RentalListing>().First(listing => listing.Plot.HasValue && listing.IsSubdivision);
        var kinds = new HashSet<PropertyKind> { example.Kind, PropertyKind.Apartment };
        var results = DemoCatalogue.Search(new(example.Mode, example.World.ToLowerInvariant(), example.TerritoryId,
            kinds, Subdivision: true, Ward: example.Ward));
        Assert.Contains(example, results);
        Assert.All(results, listing =>
        {
            Assert.Equal(example.World, listing.World);
            Assert.Equal(example.TerritoryId, listing.TerritoryId);
            var rental = Assert.IsType<RentalListing>(listing);
            Assert.Equal(example.Ward, rental.Ward);
            Assert.True(rental.IsSubdivision);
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
        var example = DemoCatalogue.Listings.OfType<RentalListing>().First(listing => listing.Plot.HasValue);
        var words = $" W{example.Ward}   p{example.Plot}  {example.Title.Split(' ')[0].ToUpperInvariant()}";
        Assert.Contains(example, DemoCatalogue.Search(new(example.Mode, Search: words)));
        Assert.Empty(DemoCatalogue.Search(new(Search: "absolutelynomatchinglisting")));
    }

    [Theory]
    [InlineData("Ward 8, Plot 12")]
    [InlineData("W8 P12")]
    public void AddressSearchMatchesTheWholeNumber(string query)
    {
        var filter = new CatalogueFilter(ListingMode.Rent, DemoCatalogue.DefaultWorld, 339);
        var exact = Assert.IsType<RentalListing>(Assert.Single(DemoCatalogue.Search(filter with { Search = query })));
        Assert.Equal(8, exact.Ward);
        Assert.Equal(12, exact.Plot);
        Assert.Empty(DemoCatalogue.Search(filter with { Search = "W8 P1" }));
        var apartment = Assert.IsType<RentalListing>(Assert.Single(DemoCatalogue.Search(filter with { Search = "apt 14 W8" })));
        Assert.Equal(14, apartment.ApartmentNumber);
    }

    [Fact]
    public void OwnerRecordsExposeOnlyPublicListingFieldsAndSearchableSellerPseudonyms()
    {
        var owners = DemoCatalogue.Listings.OfType<OwnerListing>().ToArray();
        Assert.NotEmpty(owners);
        Assert.Equal(owners.Length, owners.DistinctBy(row => row.SellerPseudonym, StringComparer.OrdinalIgnoreCase).Count());
        string[] publicFields = ["Address", "BuyNowGil", "District", "Id", "Kind", "Mode", "PriceGil", "PriceLabel",
            "RentalDays", "SellerPseudonym", "Summary", "TerritoryId", "Title", "World"];
        foreach (var owner in owners)
        {
            var record = JsonSerializer.SerializeToElement(owner);
            Assert.Equal(publicFields, record.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
            Assert.Matches("^demo-[a-z]+(-[a-z]+)*$", owner.Id);
            Assert.False(string.IsNullOrWhiteSpace(owner.SellerPseudonym));
            Assert.NotEqual(owner.Title, owner.SellerPseudonym);
            Assert.Equal(owner, Assert.Single(DemoCatalogue.Search(new(ListingMode.Buy, Search: owner.SellerPseudonym))));
            var publicTerms = $"{owner.World} {owner.District} {owner.Kind} {owner.Title}";
            Assert.Contains(owner, DemoCatalogue.Search(new(ListingMode.Buy, Search: publicTerms)));
        }
    }

    [Fact]
    public void WardAndDivisionFiltersCannotNarrowOrReorderOwnerOffers()
    {
        foreach (var sort in Enum.GetValues<ListingSort>())
        {
            var filter = new CatalogueFilter(ListingMode.Buy, DemoCatalogue.DefaultWorld, 339, Sort: sort);
            var expected = DemoCatalogue.Search(filter).Select(row => row.Id).ToArray();
            Assert.NotEmpty(expected);
            foreach (var ward in Enumerable.Range(1, 30))
                foreach (var subdivision in new[] { false, true })
                    Assert.Equal(expected, DemoCatalogue.Search(filter with { Ward = ward, Subdivision = subdivision })
                        .Select(row => row.Id));
        }
    }

    [Fact]
    public void AddressSearchDoesNotResolveAnyOwnerPlotWardApartmentOrDivision()
    {
        var filter = new CatalogueFilter(ListingMode.Buy);
        foreach (var number in Enumerable.Range(1, 60))
        {
            foreach (var field in new[] { "P", "W", "Plot ", "Ward ", "Apartment ", "Apt " })
                Assert.Empty(DemoCatalogue.Search(filter with { Search = $"{field}{number}" }));
        }
        foreach (var term in new[] { "subdivision", "main division" })
            Assert.Empty(DemoCatalogue.Search(filter with { Search = term }));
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
        var filter = new CatalogueFilter(ListingMode.Buy, "Cactuar", 339, Sort: ListingSort.PriceLowToHigh);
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
