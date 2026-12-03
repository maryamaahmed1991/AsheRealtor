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

public abstract record PropertyListing(
    string Id, string Title, string Summary, PropertyKind Kind, string World, int TerritoryId,
    long PriceGil, long? BuyNowGil = null, int? RentalDays = null)
{
    public abstract ListingMode Mode { get; }
    public virtual string? SellerPseudonym => null;
    public string District => DemoCatalogue.DistrictName(TerritoryId);
    public virtual string Address => $"{World} · {District}";

    // A rental quotes the total for the stated term. A Buy listing quotes its opening bid.
    public string PriceLabel => Mode == ListingMode.Buy
        ? $"{PriceGil.ToString("N0", CultureInfo.InvariantCulture)} gil opening bid"
        : $"{PriceGil.ToString("N0", CultureInfo.InvariantCulture)} gil / {RentalDays} days";
}

public sealed record OwnerListing : PropertyListing
{
    public override ListingMode Mode => ListingMode.Buy;
    public override string SellerPseudonym { get; }

    public OwnerListing(string id, string title, string summary, string sellerPseudonym, PropertyKind kind, string world,
        int territoryId, long openingBid, long? buyNowGil = null)
        : base(id, title, summary, kind, world, territoryId, openingBid, BuyNowGil: buyNowGil)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sellerPseudonym);
        SellerPseudonym = sellerPseudonym;
    }
}

public sealed record RentalListing : PropertyListing
{
    public override ListingMode Mode => ListingMode.Rent;
    public int Ward { get; }
    public bool IsSubdivision { get; }
    public int? Plot { get; }
    public int? ApartmentNumber { get; }
    public override string Address => Plot is { } plot
        ? $"{World} · {District} · Ward {Ward}, Plot {plot}"
        : $"{World} · {District} · Ward {Ward}, {(IsSubdivision ? "subdivision" : "main division")} · Apartment {ApartmentNumber}";

    public RentalListing(string id, string title, string summary, PropertyKind kind, string world, int territoryId,
        int ward, bool isSubdivision, int? plot, int? apartmentNumber, long totalGil, int days)
        : base(id, title, summary, kind, world, territoryId, totalGil, RentalDays: days)
    {
        Ward = ward;
        IsSubdivision = isSubdivision;
        Plot = plot;
        ApartmentNumber = apartmentNumber;
    }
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
        var words = AddressSearch.Words(filter.Search);
        var matches = Listings.Where(listing => listing.Mode == filter.Mode
            && (string.IsNullOrWhiteSpace(filter.World) || string.Equals(listing.World, filter.World.Trim(), StringComparison.OrdinalIgnoreCase))
            && (filter.TerritoryId is null || listing.TerritoryId == filter.TerritoryId)
            && (listing is not RentalListing rental || ((filter.Subdivision is null || rental.IsSubdivision == filter.Subdivision)
                && (filter.Ward is null || rental.Ward == filter.Ward)))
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
        var text = $"{listing.Title} {listing.Address} {listing.Kind} {listing.Summary}";
        if (listing is RentalListing rental)
        {
            var division = rental.IsSubdivision ? "subdivision" : "main division";
            return AddressSearch.Matches(words, rental.Ward, rental.Plot, rental.ApartmentNumber, $"{text} {division} rental access");
        }
        return AddressSearch.Matches(words, null, null, null, $"{text} {listing.SellerPseudonym} FC handover opening bid");
    }
}

internal static partial class AddressSearch
{
    // Treat address numbers as whole fields so "Plot 1" excludes plots 10 through 19.
    internal static string[] Words(string? search) => AddressField()
        .Replace((search ?? string.Empty).Replace(',', ' '), match => $"{match.Groups[1].Value[0]}{match.Groups[2].Value}")
        .Split((char[]?)null, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    internal static bool Matches(string[] words, int? ward, int? plot, int? apartment, string text)
    {
        foreach (var word in words)
        {
            var field = char.ToLowerInvariant(word[0]);
            if (field is 'w' or 'p' or 'a' && int.TryParse(word.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                int? expected = field switch { 'w' => ward, 'p' => plot, _ => apartment };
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
