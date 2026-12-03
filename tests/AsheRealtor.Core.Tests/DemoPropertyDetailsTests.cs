using AsheRealtor.Core;

namespace AsheRealtor.Core.Tests;

public sealed class DemoPropertyDetailsTests
{
    [Fact]
    public void EveryDemoHasDistinctCaptionedImagesAndPropertyFeatures()
    {
        foreach (var listing in DemoCatalogue.Listings)
        {
            var details = DemoPropertyDetails.For(listing);
            Assert.InRange(details.Photos.Count, 3, 5);
            Assert.Equal(details.Photos.Count, details.Photos.Select(photo => photo.TexturePath).Distinct().Count());
            Assert.All(details.Photos, photo =>
            {
                Assert.NotEmpty(photo.Caption);
                Assert.EndsWith(".tex", photo.TexturePath);
                Assert.False(Path.IsPathRooted(photo.TexturePath));
                Assert.True(photo.Width > 0 && photo.Height > 0);
            });
            Assert.NotEmpty(details.Features);
            Assert.All(details.Features, feature => Assert.NotEmpty(feature.Detail));
        }
    }

    [Fact]
    public void SubmersibleCountsBelongOnlyToTheSpecifiedFcOffers()
    {
        var offers = DemoCatalogue.Listings.Where(row => DemoPropertyDetails.For(row).Features.Any(feature => feature.Label == "Has subs"));
        Assert.Equal(new[] { "demo-tideglass", "demo-oarhouse", "demo-copper-compass" }, offers.Select(row => row.Id));
        var note = DemoPropertyDetails.For(offers.First()).Features.Single(f => f.Label == "Has subs");
        Assert.Contains("4 registered", note.Detail);
    }

    [Fact]
    public void OwnerDescriptionsGalleryCaptionsAndFeaturesDoNotIdentifyAnEstateAddress()
    {
        foreach (var owner in DemoCatalogue.Listings.OfType<OwnerListing>())
        {
            var details = DemoPropertyDetails.For(owner);
            var districtImage = DemoPropertyDetails.DistrictPhoto(owner.TerritoryId);
            Assert.NotNull(districtImage);
            Assert.Contains(districtImage, details.Photos);
            var text = string.Join(" ", new[] { owner.Title, owner.Summary }
                .Concat(details.Photos.Select(photo => photo.Caption))
                .Concat(details.Features.Select(feature => $"{feature.Label} {feature.Detail}")));
            Assert.DoesNotMatch(@"(?i)\b(?:ward|plot|subdivision|main division)\b|\b[wp]\s*\d+\b", text);
            Assert.DoesNotContain(owner.SellerPseudonym, text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData("demo-tideglass", "Large FC estate", "FC leadership")]
    [InlineData("demo-pearl-diver", "Small FC estate", "FC leadership")]
    [InlineData("demo-saltwind", "Medium rental", "guest access")]
    [InlineData("demo-shell-study", "Apartment", "guest access")]
    public void FirstChipDescribesThePropertyAndOffer(string id, string expected, string terms)
    {
        var listing = DemoCatalogue.Listings.Single(row => row.Id == id);
        var first = DemoPropertyDetails.For(listing).Features[0];
        Assert.Equal(expected, first.Label);
        Assert.Contains(terms, first.Detail);
    }

    [Fact]
    public void RentalFeaturesFollowTheOfferedSpaceAndBookingTerm()
    {
        foreach (var rental in DemoCatalogue.Listings.Where(row => row.Mode == ListingMode.Rent))
        {
            var details = DemoPropertyDetails.For(rental);
            Assert.Contains(details.Features, f => f.Label == "Hosted booking" && f.Detail.Contains($"{rental.RentalDays}-day"));
            Assert.DoesNotContain(details.Features, f => f.Label == "Has subs");
            if (rental.Kind != PropertyKind.Apartment) continue;
            Assert.DoesNotContain(details.Features, f => f.Label is "Outside furnished" or "Chocobo stable");
            Assert.DoesNotContain(details.Photos, p => p.Caption.Contains("mansion") || p.Caption.Contains("garden bed"));
        }
        var courtyard = DemoCatalogue.Listings.Single(row => row.Id == "demo-ochre-court");
        Assert.Contains(DemoPropertyDetails.For(courtyard).Features, f => f.Label == "Outside furnished");
        Assert.DoesNotContain(DemoPropertyDetails.For(courtyard).Features, f => f.Label == "Inside furnished");
    }

    [Fact]
    public void UnknownListingsDoNotInheritFictionalAssetsOrPhotographs()
    {
        var listing = DemoCatalogue.Listings[0] with { Id = "different-offer" };
        var details = DemoPropertyDetails.For(listing);
        Assert.Empty(details.Photos);
        Assert.Empty(details.Features);
    }
}
