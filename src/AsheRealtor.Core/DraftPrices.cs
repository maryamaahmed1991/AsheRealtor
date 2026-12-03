using System.Globalization;

namespace AsheRealtor.Core;

public sealed record DraftPrices(long OpeningGil, long? BuyNowGil)
{
    public static bool TryRead(string opening, string buyNow, out DraftPrices prices, out string message)
    {
        prices = null!;
        if (!TryReadGil(opening, out var openingGil))
        {
            message = "Enter a positive whole number for the opening bid.";
            return false;
        }

        long? buyNowGil = null;
        if (!string.IsNullOrWhiteSpace(buyNow))
        {
            if (!TryReadGil(buyNow, out var amount) || amount <= openingGil)
            {
                message = "Buy Now must exceed the opening bid. Leave it blank for bids only.";
                return false;
            }
            buyNowGil = amount;
        }

        prices = new(openingGil, buyNowGil);
        message = string.Empty;
        return true;
    }

    private static bool TryReadGil(string text, out long amount) =>
        long.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out amount) && amount > 0;
}
