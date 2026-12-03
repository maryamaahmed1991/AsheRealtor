using System.Globalization;
using System.Text.RegularExpressions;

namespace AsheRealtor.Core;

public enum ListingMode { Buy, Rent }
public enum PropertyKind { Small, Medium, Large, Apartment }
public enum ListingSort { Featured, PriceLowToHigh, PriceHighToLow }

public sealed record CatalogueFilter(
    ListingMode Mode = ListingMode.Buy,
    string? World = null,
    int? TerritoryId = null,
    IReadOnlySet<PropertyKind>? Kinds = null,
    string Search = "",
    ListingSort Sort = ListingSort.Featured,
    bool? Subdivision = null,
    int? Ward = null);

public sealed record PropertyListing(
    string Id, string Title, string Summary, ListingMode Mode, PropertyKind Kind,
    string World, int TerritoryId, int Ward, bool IsSubdivision, int? Plot, int? ApartmentNumber,
    long PriceGil, long? BuyNowGil = null, int? RentalDays = null)
{
    public string District => DemoCatalogue.DistrictName(TerritoryId);
    public string Address => Plot is { } plot
        ? $"{World} · {District} · Ward {Ward}, Plot {plot}"
        : $"{World} · {District} · Ward {Ward}, {(IsSubdivision ? "subdivision" : "main division")} · Apartment {ApartmentNumber}";

    // A rental quotes the total for the stated term. A Buy listing quotes its opening bid.
    public string PriceLabel => Mode == ListingMode.Buy
        ? $"{PriceGil.ToString("N0", CultureInfo.InvariantCulture)} gil opening bid"
        : $"{PriceGil.ToString("N0", CultureInfo.InvariantCulture)} gil / {RentalDays} days";
}

public static partial class DemoCatalogue
{
    public const string DefaultWorld = "Cactuar";

    public static IReadOnlyList<PropertyListing> Listings { get; } = Array.AsReadOnly(CreateListings());
    public static IReadOnlyList<string> Worlds { get; } = Array.AsReadOnly(Listings.Select(listing => listing.World)
        .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray());

    public static string DistrictName(int territoryId) => EstateEvidence.DistrictName(territoryId) ?? "Unknown district";

    public static IReadOnlyList<PropertyListing> Search(CatalogueFilter filter, Func<PropertyListing, long>? displayedPrice = null)
    {
        // Treat address numbers as whole fields so "Plot 1" excludes plots 10 through 19.
        var query = (filter.Search ?? string.Empty).Replace(',', ' ');
        var words = AddressField().Replace(query, match => $"{match.Groups[1].Value[0]}{match.Groups[2].Value}")
            .Split((char[]?)null,
            StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var matches = Listings.Where(listing => listing.Mode == filter.Mode
            && (string.IsNullOrWhiteSpace(filter.World) || string.Equals(listing.World, filter.World.Trim(), StringComparison.OrdinalIgnoreCase))
            && (filter.TerritoryId is null || listing.TerritoryId == filter.TerritoryId)
            && (filter.Subdivision is null || listing.IsSubdivision == filter.Subdivision)
            && (filter.Ward is null || listing.Ward == filter.Ward)
            && (filter.Kinds is not { Count: > 0 } || filter.Kinds.Contains(listing.Kind))
            && (words.Length == 0 || MatchesWords(listing, words)));

        displayedPrice ??= static listing => listing.PriceGil;
        return (filter.Sort switch
        {
            ListingSort.PriceLowToHigh => matches.OrderBy(displayedPrice),
            ListingSort.PriceHighToLow => matches.OrderByDescending(displayedPrice),
            _ => matches,
        }).ToArray();
    }

    public static PropertyListing? ResolveSelection(IReadOnlyList<PropertyListing> visible, string? selectedId)
    {
        foreach (var listing in visible)
        {
            if (string.Equals(listing.Id, selectedId, StringComparison.Ordinal))
                return listing;
        }
        return visible.Count == 0 ? null : visible[0];
    }

    private static bool MatchesWords(PropertyListing listing, string[] words)
    {
        var division = listing.IsSubdivision ? "subdivision" : "main division";
        var terms = listing.Mode == ListingMode.Buy ? "FC handover opening bid" : "rental access";
        var text = $"{listing.Title} {listing.Address} {listing.Kind} {division} {terms} {listing.Summary}";
        foreach (var word in words)
        {
            var field = char.ToLowerInvariant(word[0]);
            if (field is 'w' or 'p' or 'a' && int.TryParse(word.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                int? expected = field switch { 'w' => listing.Ward, 'p' => listing.Plot, _ => listing.ApartmentNumber };
                if (expected != number)
                    return false;
            }
            else if (!text.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        return true;
    }

    [GeneratedRegex(@"\b(ward|plot|apartment|apt|w|p)\s*(\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddressField();
}
