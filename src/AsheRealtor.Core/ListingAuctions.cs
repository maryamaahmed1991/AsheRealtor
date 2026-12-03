namespace AsheRealtor.Core;

public enum AuctionListingState { Open, Won, BoughtNow, NoBids }

public readonly record struct AuctionListingSummary(AuctionListingState State, long PriceGil, int BidCount,
    TimeSpan Remaining, DateTimeOffset EndsAt)
{
    public bool IsOpen => State == AuctionListingState.Open;
    public string StatusLabel => State switch
    {
        AuctionListingState.Open => "Open for bids",
        AuctionListingState.Won => "Winner selected",
        AuctionListingState.BoughtNow => "Buy Now accepted",
        _ => "Ended without bids",
    };

    public string Countdown
    {
        get
        {
            if (!IsOpen) return "Ended";
            var t = TimeSpan.FromSeconds(Math.Ceiling(Remaining.TotalSeconds));
            return t.Days > 0 ? $"{t.Days}d {t.Hours:D2}:{t.Minutes:D2}:{t.Seconds:D2}"
                : $"{t.Hours:D2}:{t.Minutes:D2}:{t.Seconds:D2}";
        }
    }
}

/// <summary>Buyer-side sample auctions for one local browsing session. The UI owns and updates this on one thread.</summary>
public sealed class ListingAuctions
{
    public const ulong Rowan = 2, Wren = 3;
    // A session-local participant, independent of game character and account IDs.
    public const ulong LocalBidder = 8;
    private readonly TimeProvider clock;
    private readonly Dictionary<string, Auction> sales = new(StringComparer.Ordinal);
    private DateTimeOffset now;
    private DateTimeOffset nextDeadline = DateTimeOffset.MaxValue;
    public int Revision { get; private set; }

    public ListingAuctions(TimeProvider? clock = null)
    {
        this.clock = clock ?? TimeProvider.System;
        now = this.clock.GetUtcNow();
        var index = 0;
        foreach (var listing in DemoCatalogue.Listings)
        {
            if (listing.Mode != ListingMode.Buy) continue;
            var sale = Seed(listing, index++, now);
            sales.Add(listing.Id, sale);
            if (sale.EndsAt < nextDeadline) nextDeadline = sale.EndsAt;
        }
    }

    // Checking every frame normally costs only one clock read and a timestamp comparison.
    public void Tick()
    {
        var timestamp = clock.GetUtcNow();
        if (timestamp > now) now = timestamp;
        if (now < nextDeadline) return;

        nextDeadline = DateTimeOffset.MaxValue;
        foreach (var (id, sale) in sales)
        {
            if (sale.ClosedAt.HasValue) continue;
            if (sale.EndsAt <= now)
            {
                sales[id] = sale.Close(now);
                Revision++;
            }
            else if (sale.EndsAt < nextDeadline)
                nextDeadline = sale.EndsAt;
        }
    }

    /// <summary>Read the state as of the most recent Tick. Actions also tick before accepting a bid.</summary>
    public Auction GetAuction(string id) => sales[id];

    public AuctionListingSummary Summary(string id)
    {
        var sale = sales[id];
        var state = sale.ClosedAt is null ? AuctionListingState.Open
            : sale.SelectedBid is null ? AuctionListingState.NoBids
            : sale.SelectedBid.IsBuyNow ? AuctionListingState.BoughtNow : AuctionListingState.Won;
        return new(state, sale.HighestBid?.Amount ?? sale.OpeningBid, sale.History.Count,
            state == AuctionListingState.Open ? sale.EndsAt - now : TimeSpan.Zero, sale.ClosedAt ?? sale.EndsAt);
    }

    public void PlaceBid(string id, ulong bidder, long amount)
    {
        Tick();
        sales[id] = sales[id].PlaceBid(bidder, amount, now);
        Revision++;
    }

    public void BuyNow(string id, ulong bidder)
    {
        Tick();
        sales[id] = sales[id].BuyNow(bidder, now);
        Revision++;
    }

    public static string BidderName(ulong id, string? localPseudonym = null) => id switch
    {
        Rowan => "Rowan", Wren => "Wren", 4 => "Iris Vale", 5 => "Kestrel Reed",
        6 => "Aster Finch", 7 => "Mira Sol", LocalBidder => localPseudonym ?? "Local bidder", _ => "Unknown bidder",
    };

    private static Auction Seed(PropertyListing listing, int index, DateTimeOffset start)
    {
        ReadOnlySpan<int> minutesLeft = [1097, 148, 2926, 3, 513, 1581, 47];
        var deadline = start.AddMinutes(minutesLeft[index % minutesLeft.Length]).AddSeconds(42 + index);
        var sale = new Auction(1, listing.PriceGil, start.AddHours(-18 - index), deadline, listing.BuyNowGil);
        ReadOnlySpan<int> bidCounts = [4, 0, 3, 2, 1];
        var count = bidCounts[index % bidCounts.Length];
        var step = Math.Clamp(listing.PriceGil / 40 / 50_000 * 50_000, 50_000L, 1_000_000L);
        for (var bid = 0; bid < count; bid++)
        {
            var amount = listing.PriceGil + bid * step;
            if (amount >= listing.BuyNowGil) break;
            var remaining = count - bid;
            var accepted = start.AddMinutes(-(remaining * remaining * 18 + index * 5 + 1));
            sale = sale.PlaceBid((ulong)(4 + (index + bid) % 4), amount, accepted);
        }
        return sale;
    }
}
