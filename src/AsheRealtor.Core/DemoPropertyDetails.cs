namespace AsheRealtor.Core;

public sealed record ListingPhoto(string TexturePath, string Caption, int Width, int Height);
public enum ListingFeatureKind { Other, InteriorFurnishings, OutdoorFurnishings, Submersibles }
public sealed record ListingFeature(string Label, string Detail, ListingFeatureKind Kind = ListingFeatureKind.Other);

public sealed record DemoPropertyDetails(IReadOnlyList<ListingPhoto> Photos, IReadOnlyList<ListingFeature> Features)
{
    private static readonly ListingPhoto FurnishedRoom = GuidePhoto(151553, "A furnished lounge with a hearth and bookcases");
    private static readonly ListingPhoto Exteriors = GuidePhoto(151551, "Riviera cottages and terraced yards");
    private static readonly ListingPhoto Garden = GuidePhoto(151792, "A planted outdoor garden bed");
    private static readonly ListingPhoto Stable = GuidePhoto(151961, "A sheltered chocobo stable");
    private static readonly ListingPhoto Music = GuidePhoto(152411, "An orchestrion for an estate music room");
    private static readonly ListingPhoto Studio = GuidePhoto(152721, "Mannequins in a dressing studio");
    // The game's named Phasmascape furnishings supply these five neighborhood views.
    private static readonly ListingPhoto Mist = Panorama(1375, "Mist coastline and hillside estates");
    private static readonly ListingPhoto Lavender = Panorama(1374, "Tree-lined homes in the Lavender Beds");
    private static readonly ListingPhoto Goblet = Panorama(1373, "The Goblet's sandstone terraces");
    private static readonly ListingPhoto Shirogane = Panorama(1376, "Shirogane's tiled roofs and island cliffs");
    private static readonly ListingPhoto Empyreum = Panorama(1377, "Empyreum's stone towers and spires");
    private static readonly DemoPropertyDetails Empty = new(Array.Empty<ListingPhoto>(), Array.Empty<ListingFeature>());
    private static readonly Dictionary<string, DemoPropertyDetails> Examples =
        DemoCatalogue.Listings.ToDictionary(listing => listing.Id, Create, StringComparer.Ordinal);

    // Only authored demo offers have example features. Never infer an actual seller's fittings or FC assets from an address.
    public static DemoPropertyDetails For(PropertyListing listing) => Examples.GetValueOrDefault(listing.Id, Empty);

    public static ListingPhoto? DistrictPhoto(int territoryId) => territoryId switch
    {
        339 => Mist, 340 => Lavender, 341 => Goblet, 641 => Shirogane, 979 => Empyreum, _ => null,
    };

    private static ListingPhoto Panorama(int model, string caption) =>
        new($"bgcommon/hou/indoor/general/{model}/texture/fun_b0_m{model}_0d_d.tex", caption, 512, 256);

    private static ListingPhoto GuidePhoto(int icon, string caption) =>
        new($"ui/icon/{icon / 1000 * 1000:D6}/en/{icon:D6}_hr1.tex", caption, 560, 400);

    private static ListingPhoto Interior(PropertyListing listing)
    {
        var (firstIcon, style) = listing.TerritoryId switch
        {
            339 => (82107, "Riviera"), 340 => (82104, "Glade"), 341 => (82101, "Oasis"),
            641 => (82113, "Far Eastern"), 979 => (82110, "Highland"),
            _ => throw new ArgumentOutOfRangeException(nameof(listing)),
        };
        var (index, size) = listing.Kind switch
        {
            PropertyKind.Small => (0, "cottage"), PropertyKind.Medium => (1, "house"), PropertyKind.Large => (2, "mansion"),
            _ => throw new ArgumentOutOfRangeException(nameof(listing)),
        };
        return new($"ui/icon/082000/{firstIcon + index:D6}_hr1.tex", $"{style} {size} interior design", 752, 336);
    }

    private static DemoPropertyDetails Create(PropertyListing listing)
    {
        var id = listing.Id;
        var apartment = listing.Kind == PropertyKind.Apartment;
        var outdoorVenue = id is "demo-ochre-court" or "demo-lantern-lane";
        var furnishedYard = outdoorVenue || id is "demo-tideglass" or "demo-willow-bell" or "demo-fernlight"
            or "demo-indigo-court" or "demo-northlight" or "demo-tall-mast" or "demo-foxglove";
        var stable = outdoorVenue || id is "demo-willow-bell" or "demo-foxglove";
        var subs = id switch { "demo-tideglass" => 4, "demo-oarhouse" => 3, "demo-copper-compass" => 2, _ => 0 };

        var propertyType = listing.Mode == ListingMode.Buy ? $"{listing.Kind} FC estate" :
            apartment ? "Apartment" : $"{listing.Kind} rental";
        var features = new List<ListingFeature>
        {
            new(propertyType, listing.Mode == ListingMode.Buy
                ? "The buyer takes over FC leadership after meeting the in-game requirements. The estate belongs to the FC."
                : "The host retains ownership and arranges guest access for the booked term."),
        };
        if (!outdoorVenue)
            features.Add(new("Inside furnished", listing.Mode == ListingMode.Buy
                ? "The fictional FC listing includes the installed indoor furnishings."
                : "The host provides a furnished indoor space for the agreed booking.", ListingFeatureKind.InteriorFurnishings));
        if (furnishedYard)
            features.Add(new("Outside furnished", outdoorVenue
                ? "The booked venue is the host's furnished outdoor area."
                : "The fictional FC listing includes the garden's installed outdoor furnishings.", ListingFeatureKind.OutdoorFurnishings));
        if (subs > 0)
            features.Add(new("Has subs", $"The example FC has {subs} registered workshop submersibles.", ListingFeatureKind.Submersibles));
        if (stable) features.Add(new("Chocobo stable", "The example yard includes a sheltered chocobo stable."));
        if (listing.Mode == ListingMode.Rent)
            features.Add(new("Hosted booking", $"The host arranges access during the {listing.RentalDays}-day term and retains the property."));

        var room = id switch
        {
            "demo-tideglass" or "demo-saltwind" or "demo-indigo-court" or "demo-vaulted-set" => "Performance floor",
            "demo-pearl-diver" or "demo-copper-compass" or "demo-northlight" => "Map room",
            "demo-gull-and-ink" or "demo-shell-study" => "Writing desk",
            "demo-sunworn" or "demo-fern-atelier" => "Exhibition space",
            "demo-blue-lantern" or "demo-oarhouse" or "demo-tide-table" or "demo-tall-mast" or "demo-foxglove" => "Dining hall",
            "demo-willow-bell" or "demo-waxwing" or "demo-thawlight" => "Fireside seating",
            "demo-mariner-studio" or "demo-seamark" or "demo-bell-view" => "Portrait studio",
            "demo-paper-crane" or "demo-rain-window" => "Tea service",
            "demo-fernlight" or "demo-moss-room" => "Indoor greenery",
            "demo-kiln-room" => "Pottery display", "demo-lantern-lane" => "Tea garden",
            "demo-ochre-court" => "Market courtyard", "demo-archers-rest" => "Meeting hall", _ => null,
        };
        if (room is not null) features.Add(new(room, listing.Summary));

        var district = DistrictPhoto(listing.TerritoryId)!;
        List<ListingPhoto> photos;
        if (apartment)
            photos = [FurnishedRoom, district, id == "demo-bell-view" ? Studio : Music];
        else if (outdoorVenue)
            photos = [district, Garden, Stable];
        else
        {
            var interior = Interior(listing);
            var hero = listing.Mode == ListingMode.Rent || listing.Kind == PropertyKind.Small ? FurnishedRoom :
                listing.TerritoryId == 339 ? Exteriors : district;
            photos = [hero, interior];
            if (hero != FurnishedRoom) photos.Add(FurnishedRoom);
            if (hero != district) photos.Add(district);
            if (stable) photos.Add(Stable);
            else if (furnishedYard) photos.Add(Garden);
            else if (listing.Mode == ListingMode.Rent) photos.Add(room == "Portrait studio" ? Studio : Music);
        }
        return new(photos.AsReadOnly(), features.AsReadOnly());
    }
}
