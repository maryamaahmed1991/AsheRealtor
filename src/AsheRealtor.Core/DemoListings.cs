namespace AsheRealtor.Core;

public static partial class DemoCatalogue
{
    // Fictional offers on real world, ward and plot layouts. Featured order is editorial and stable.
    private static PropertyListing[] CreateListings() =>
    [
        Buy("tideglass", "Tideglass Hall", "Guests can watch a company concert from the open floor or head upstairs for a view of the stage. The furnished garden doubles as a gathering spot between shows. Downstairs, the company workshop runs four submersibles.",
            339, 8, 5, PropertyKind.Large, 68_000_000, 85_000_000),
        Buy("pearl-diver", "Pearl Diver Cottage", "A map table anchors the main room of this small Mist cottage. There's space for the crew to plan a voyage together, and a tucked-away reading nook for quieter evenings.",
            339, 8, 19, PropertyKind.Small, 7_500_000, 10_000_000),
        Buy("blue-lantern", "Blue Lantern House", "A blue-painted FC house fitted for weekly company dinners. The listing is for the FC master handover.",
            339, 8, 1, PropertyKind.Medium, 24_000_000),
        Buy("gull-and-ink", "Gull & Ink", "A small FC hall with a scribe's counter and a private meeting table.",
            339, 12, 10, PropertyKind.Small, 6_800_000),
        Buy("oarhouse", "The Oarhouse", "A nautical FC gathering hall with a long mess table and a gallery of fishing trophies.",
            339, 9, 44, PropertyKind.Medium, 23_000_000, 32_000_000),
        Buy("willow-bell", "Willow Bell Hall", "The Willow Bell FC meets in a timber hall around a central hearth.",
            340, 4, 6, PropertyKind.Large, 62_000_000),
        Buy("fernlight", "Fernlight Cottage", "A small FC estate with an indoor conservatory and a quiet corner for two.",
            340, 15, 39, PropertyKind.Small, 8_800_000, 12_000_000),
        Buy("copper-compass", "Copper Compass", "A caravan-themed FC hall with an audience chamber and a company map room.",
            341, 5, 12, PropertyKind.Medium, 21_000_000, 29_000_000),
        Buy("sunworn", "Sunworn Gallery", "An FC looking for a new master for its stone hall and two exhibition floors.",
            341, 11, 43, PropertyKind.Large, 57_000_000),
        Buy("indigo-court", "Indigo Court", "A festival FC's gathering place with a lantern court and an indoor performance floor.",
            641, 6, 16, PropertyKind.Large, 73_000_000, 94_000_000),
        Buy("paper-crane", "Paper Crane House", "A Shirogane FC hall furnished for tea service and small company gatherings.",
            641, 14, 38, PropertyKind.Medium, 26_000_000),
        Buy("northlight", "Northlight Lodge", "A company lodge with a fireplace, a long dining table and a display of expedition maps.",
            979, 7, 8, PropertyKind.Medium, 22_800_000, 31_000_000),
        Buy("waxwing", "Waxwing House", "A small Ishgardian FC hall with a compact library and a warming hearth.",
            979, 14, 34, PropertyKind.Small, 6_600_000),
        Buy("tall-mast", "Tall Mast House", "An FC venue with a captain's table and a gallery for company events.",
            339, 3, 29, PropertyKind.Medium, 22_000_000, world: "Balmung"),
        Buy("foxglove", "Foxglove Hall", "A woodland FC hall arranged for communal dinners and storytelling.",
            340, 10, 58, PropertyKind.Large, 56_000_000, world: "Odin"),

        Rent("mariner-studio", "Mariner's Portrait Studio", "Reserve the furnished photo studio for an agreed session during the access period.",
            339, 8, 12, PropertyKind.Small, 80_000, 7),
        Rent("saltwind", "Saltwind Assembly Room", "The host offers a performance floor and space to rehearse with a small cast.",
            339, 8, 7, PropertyKind.Medium, 280_000, 14),
        Rent("tide-table", "The Tide Table", "Reserve the dining hall for a company banquet. Event timing is arranged with the host.",
            339, 11, 15, PropertyKind.Large, 475_000, 7),
        Apartment("shell-study", "Seashell Study", "Book time at the writing desk for a quiet roleplay scene in the host's apartment.",
            339, 8, false, 14, 35_000, 7),
        Rent("seamark", "Seamark Cottage", "A whitewashed cottage set for small gatherings and indoor portraits.",
            339, 19, 50, PropertyKind.Small, 120_000, 14),
        Rent("fern-atelier", "Fern & Flax Atelier", "Reserve the greenhouse set for group portraits or a seasonal exhibition.",
            340, 4, 11, PropertyKind.Medium, 190_000, 14),
        Apartment("moss-room", "Moss Room", "A plant-filled apartment available for scheduled reading groups during the booking.",
            340, 4, true, 27, 48_000, 7),
        Rent("ochre-court", "Ochre Court", "A host-run courtyard venue for a private market night or a company celebration.",
            341, 6, 5, PropertyKind.Large, 540_000, 7),
        Rent("kiln-room", "The Kiln Room", "Book access to a pottery-themed set with a tiled counter and a small display wall.",
            341, 3, 47, PropertyKind.Small, 64_000, 7),
        Rent("lantern-lane", "Lantern Lane", "Reserve the tea garden for an evening gathering and arrange access with the host.",
            641, 6, 8, PropertyKind.Medium, 195_000, 7),
        Apartment("rain-window", "Rain Window", "A quiet apartment with a tea table available for scheduled photo sessions.",
            641, 17, true, 8, 42_000, 7),
        Rent("thawlight", "Thawlight Hearth", "Host a small reading or a company supper around the hearth during the booking.",
            979, 7, 3, PropertyKind.Small, 72_000, 7),
        Rent("vaulted-set", "The Vaulted Stage", "A high-ceilinged event set available for scheduled rehearsals and performances.",
            979, 7, 52, PropertyKind.Large, 680_000, 14),
        Apartment("bell-view", "Bell View Studio", "A bookable apartment set for winter portraits and private scenes.",
            979, 2, false, 31, 52_000, 7, "Balmung"),
        Rent("archers-rest", "Archer's Rest", "A woodland meeting hall for a short company retreat.",
            340, 9, 21, PropertyKind.Medium, 225_000, 14, "Odin"),
    ];

    private static PropertyListing Buy(string slug, string title, string summary, int territoryId, int ward, int plot,
        PropertyKind kind, long openingBid, long? buyNowGil = null, string world = DefaultWorld) =>
        new($"demo-{slug}", title, summary, ListingMode.Buy, kind, world, territoryId, ward, plot > 30, plot, null,
            openingBid, BuyNowGil: buyNowGil);

    private static PropertyListing Rent(string slug, string title, string summary, int territoryId, int ward, int plot,
        PropertyKind kind, long totalGil, int days, string world = DefaultWorld) =>
        new($"demo-{slug}", title, summary, ListingMode.Rent, kind, world, territoryId, ward, plot > 30, plot, null,
            totalGil, RentalDays: days);

    private static PropertyListing Apartment(string slug, string title, string summary, int territoryId, int ward,
        bool subdivision, int apartmentNumber, long totalGil, int days, string world = DefaultWorld) =>
        new($"demo-{slug}", title, summary, ListingMode.Rent, PropertyKind.Apartment, world, territoryId, ward,
            subdivision, null, apartmentNumber, totalGil, RentalDays: days);
}
