namespace AsheRealtor.Core;

public static class LotterySearch
{
    // The caller supplies the report for the selected world and district only.
    public static IReadOnlyList<PaissaPlot> Find(IReadOnlyList<PaissaPlot> plots, CatalogueFilter filter,
        DateTimeOffset now)
    {
        var words = AddressSearch.Words(filter.Search);
        var district = DemoCatalogue.DistrictName(filter.TerritoryId ?? 0);
        var matches = plots.Where(plot => plot.IsOpenForEntryAt(now)
            && (filter.Ward is null || plot.Ward == filter.Ward)
            && (filter.Subdivision is null || plot.IsSubdivision == filter.Subdivision)
            && (filter.Kinds is not { Count: > 0 } || filter.Kinds.Contains(plot.Kind))
            && (words.Length == 0 || AddressSearch.Matches(words, plot.Ward, plot.Plot, null,
                $"{filter.World} {district} {plot.Kind} FC lottery {(plot.IsSubdivision ? "subdivision" : "main division")}")));
        return (filter.Sort switch
        {
            ListingSort.PriceLowToHigh => matches.OrderBy(p => p.PriceGil).ThenBy(p => p.Ward).ThenBy(p => p.Plot),
            ListingSort.PriceHighToLow => matches.OrderByDescending(p => p.PriceGil).ThenBy(p => p.Ward).ThenBy(p => p.Plot),
            _ => matches.OrderBy(p => p.Ward).ThenBy(p => p.Plot),
        }).ToArray();
    }
}
