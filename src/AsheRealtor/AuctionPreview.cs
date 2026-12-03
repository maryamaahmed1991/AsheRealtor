using System.Globalization;
using AsheRealtor.Core;
using Dalamud.Bindings.ImGui;

namespace AsheRealtor;

internal sealed class AuctionPreview
{
    private const ulong Seller = 1;
    private const ulong Rowan = 2;
    private const ulong Wren = 3;
    private static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;
    private Auction? auction;
    private ulong bidder = Rowan;
    private string amountText = string.Empty;
    private string feedback = string.Empty;

    public bool IsClosed => auction?.ClosedAt.HasValue == true;

    public void Draw(long openingGil, long? buyNowGil, bool showTerms = true)
    {
        ImGui.TextWrapped(showTerms ? "Auction rehearsal · Dummy data" : "Auction rehearsal");
        ImGui.TextWrapped("Try bidding with two fictional buyers and simulated gil.");
        ImGui.Spacing();

        if (auction is null)
        {
            if (openingGil <= 0)
                ImGui.TextWrapped("Set a positive opening bid in the draft to start.");
            else if (buyNowGil <= openingGil)
                ImGui.TextWrapped("Set Buy Now above the opening bid in the draft, or leave it off.");
            else
            {
                if (showTerms)
                    DrawTerms(openingGil, buyNowGil);
                if (ImGui.Button("Start rehearsal"))
                {
                    auction = new Auction(Seller, openingGil, Start, Start.AddDays(1), buyNowGil);
                    amountText = openingGil.ToString(CultureInfo.InvariantCulture);
                    bidder = Rowan;
                    feedback = string.Empty;
                }
            }
            return;
        }

        if (showTerms)
            DrawTerms(auction.OpeningBid, auction.BuyNowPrice);
        ImGui.Separator();
        if (auction.ClosedAt.HasValue)
        {
            ImGui.TextWrapped(auction.SelectedBid is { } selected
                ? $"{NameOf(selected.BidderId)} was selected for {selected.Amount:N0} gil."
                : "Deadline reached with no bids.");
        }
        else
        {
            DrawBidding(auction);
        }

        if (feedback.Length > 0)
            ImGui.TextWrapped(feedback);
        ImGui.Spacing();
        if (ImGui.Button("Reset rehearsal"))
        {
            auction = null;
            feedback = string.Empty;
        }
    }

    private static void DrawTerms(long opening, long? buyNow)
    {
        ImGui.TextWrapped($"Opening bid   {opening:N0} gil");
        if (buyNow is { } price)
            ImGui.TextWrapped($"Buy Now   {price:N0} gil");
    }

    private void DrawBidding(Auction active)
    {
        ImGui.TextWrapped(active.HighestBid is { } leading
            ? $"{NameOf(leading.BidderId)} leads at {leading.Amount:N0} gil."
            : "Waiting for the first bid.");
        ImGui.Spacing();
        ImGui.TextUnformatted("Test bidder");
        if (ImGui.RadioButton("Rowan", bidder == Rowan))
            bidder = Rowan;
        ImGui.SameLine();
        if (ImGui.RadioButton("Wren", bidder == Wren))
            bidder = Wren;

        ImGui.TextUnformatted("Bid amount (gil)");
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##realtorBidAmount", "Whole gil", ref amountText, 32);
        if (ImGui.Button("Place bid"))
            PlaceBid(active);
        if (active.BuyNowPrice.HasValue)
        {
            ImGui.SameLine();
            if (ImGui.Button("Buy Now"))
            {
                auction = active.BuyNow(bidder, Start);
                feedback = "Buy Now ended the rehearsal.";
            }
        }
        ImGui.Spacing();
        if (ImGui.Button("Jump to deadline"))
        {
            auction = active.Close(active.EndsAt);
            feedback = string.Empty;
        }
    }

    private void PlaceBid(Auction active)
    {
        if (!long.TryParse(amountText, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            feedback = "Enter a positive whole number of gil using digits only.";
            return;
        }
        try
        {
            auction = active.PlaceBid(bidder, amount, Start);
            feedback = string.Empty;
            if (amount < long.MaxValue)
                amountText = (amount + 1).ToString(CultureInfo.InvariantCulture);
        }
        catch (ArgumentOutOfRangeException)
        {
            feedback = active.BuyNowPrice is { } price && amount >= price
                ? $"Use Buy Now for {price:N0} gil."
                : active.HighestBid is { } high
                    ? $"Enter a bid above {high.Amount:N0} gil."
                    : $"Enter at least the opening bid of {active.OpeningBid:N0} gil.";
        }
    }

    private static string NameOf(ulong bidderId) => bidderId == Rowan ? "Rowan" : "Wren";
}
