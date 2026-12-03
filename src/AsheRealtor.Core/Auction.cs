using System.Collections.Immutable;

namespace AsheRealtor.Core;

public sealed record AuctionBid(ulong BidderId, long Amount, DateTimeOffset PlacedAt, bool IsBuyNow = false);

/// <summary>A local auction. Each successful action returns a new snapshot.</summary>
public sealed record Auction
{
    public ulong SellerId { get; }
    public long OpeningBid { get; }
    public long? BuyNowPrice { get; }
    public DateTimeOffset OpensAt { get; }
    public DateTimeOffset EndsAt { get; }
    public ImmutableList<AuctionBid> History { get; private init; } = [];
    public AuctionBid? HighestBid => History.Count == 0 ? null : History[^1];
    public DateTimeOffset? ClosedAt { get; private init; }
    public AuctionBid? SelectedBid => ClosedAt.HasValue ? HighestBid : null;

    public Auction(ulong sellerId, long openingBid, DateTimeOffset opensAt, DateTimeOffset endsAt, long? buyNowPrice = null)
    {
        ArgumentOutOfRangeException.ThrowIfZero(sellerId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(openingBid);
        if (endsAt <= opensAt)
            throw new ArgumentOutOfRangeException(nameof(endsAt), "The auction must end after it opens.");
        if (buyNowPrice.HasValue && buyNowPrice <= openingBid)
            throw new ArgumentOutOfRangeException(nameof(buyNowPrice), "Buy Now must exceed the opening bid.");

        SellerId = sellerId;
        OpeningBid = openingBid;
        OpensAt = opensAt;
        EndsAt = endsAt;
        BuyNowPrice = buyNowPrice;
    }

    public bool IsAcceptingBidsAt(DateTimeOffset now) => ClosedAt is null && now >= OpensAt && now < EndsAt;

    public Auction PlaceBid(ulong bidderId, long amount, DateTimeOffset now)
    {
        ValidateBidder(bidderId, now);
        if (BidAmountError(amount) is { } error)
            throw new ArgumentOutOfRangeException(nameof(amount), error);

        return this with { History = History.Add(new AuctionBid(bidderId, amount, now)) };
    }

    public string? BidAmountError(long amount)
    {
        if (amount < OpeningBid)
            return $"The opening bid is {OpeningBid:N0} gil.";
        if (HighestBid is { } current && amount <= current.Amount)
            return $"Bid above {current.Amount:N0} gil.";
        if (BuyNowPrice is { } price && amount >= price)
            return $"Choose Buy Now for {price:N0} gil.";
        return null;
    }

    public Auction BuyNow(ulong bidderId, DateTimeOffset now)
    {
        ValidateBidder(bidderId, now);
        var price = BuyNowPrice ?? throw new InvalidOperationException("This auction has no Buy Now price.");
        return this with { History = History.Add(new AuctionBid(bidderId, price, now, IsBuyNow: true)), ClosedAt = now };
    }

    public Auction Close(DateTimeOffset now)
    {
        if (ClosedAt.HasValue)
            return this;
        if (now < EndsAt)
            throw new InvalidOperationException("The auction deadline has not been reached.");
        return this with { ClosedAt = EndsAt };
    }

    private void ValidateBidder(ulong bidderId, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfZero(bidderId);
        if (bidderId == SellerId)
            throw new InvalidOperationException("The seller cannot bid on their own auction.");
        if (!IsAcceptingBidsAt(now))
            throw new InvalidOperationException("The auction is closed to bids.");
        if (HighestBid is { } current && now < current.PlacedAt)
            throw new InvalidOperationException("The action predates the current bid.");
    }
}
