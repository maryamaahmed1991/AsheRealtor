using System.Globalization;
using System.Numerics;
using AsheRealtor.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using static AsheRealtor.RealtorStyle;

namespace AsheRealtor;

internal sealed class ListingAuctionPanel
{
    private const int HistoryPage = 6;
    private string? activeId;
    private string amount = string.Empty;
    private ulong bidder = ListingAuctions.Rowan;
    private int visibleBids = HistoryPage;
    private string feedback = string.Empty;

    public bool DrawActions(PropertyListing row, ListingAuctions auctions)
    {
        var sale = auctions.GetAuction(row.Id);
        if (activeId != row.Id)
        {
            activeId = row.Id;
            amount = SuggestedBid(sale);
            visibleBids = HistoryPage;
            feedback = string.Empty;
        }
        if (sale.ClosedAt.HasValue)
        {
            if (sale.SelectedBid is { } selected)
                ImGui.TextWrapped($"{ListingAuctions.BidderName(selected.BidderId)} · {selected.Amount:N0} gil");
            else
                ImGui.TextWrapped($"Closed {sale.ClosedAt.Value.ToLocalTime():MMM d, HH:mm:ss}");
            return false;
        }

        ImGui.TextUnformatted("Demo bidder");
        if (ImGui.RadioButton("Rowan", bidder == ListingAuctions.Rowan)) bidder = ListingAuctions.Rowan;
        ImGui.SameLine();
        if (ImGui.RadioButton("Wren", bidder == ListingAuctions.Wren)) bidder = ListingAuctions.Wren;
        ImGui.TextUnformatted("Your bid (gil)");
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputTextWithHint("##listingBidAmount", "Whole gil", ref amount, 32))
            feedback = string.Empty;
        var changed = false;
        ImGui.PushStyleColor(ImGuiCol.Button, Accent);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Vector4.Lerp(Accent, Vector4.One, .15f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Vector4.Lerp(Accent, Vector4.One, .25f));
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(.06f, .08f, .10f, 1));
        var bidClicked = ImGui.Button("Place bid", new Vector2(-1, 0));
        ImGui.PopStyleColor(4);
        if (bidClicked)
            changed = Submit(row.Id, auctions, false);
        if (sale.BuyNowPrice is { } price &&
            ImGui.Button($"Buy Now · {price:N0} gil###Buy Now", new Vector2(-1, 0)))
            changed = Submit(row.Id, auctions, true) || changed;
        if (feedback.Length > 0) ImGui.TextWrapped(feedback);
        return changed;
    }

    public void DrawHistory(PropertyListing row, ListingAuctions auctions)
    {
        var history = auctions.GetAuction(row.Id).History;
        if (history.Count == 0)
        {
            ImGui.TextWrapped(auctions.GetAuction(row.Id).ClosedAt.HasValue ? "No bids were placed." : "No bids yet.");
            return;
        }
        var width = ImGui.GetContentRegionAvail().X;
        var wide = width >= 440 * ImGuiHelpers.GlobalScale;
        var columns = wide ? 3 : 2;
        if (ImGui.BeginTable("##auctionHistory", columns, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
        {
            ImGui.TableSetupColumn("Bidder", ImGuiTableColumnFlags.WidthStretch, wide ? 1.05f : 1.32f);
            ImGui.TableSetupColumn("Bid (gil)", ImGuiTableColumnFlags.WidthStretch, 1);
            if (wide) ImGui.TableSetupColumn("Local time", ImGuiTableColumnFlags.WidthStretch, 1.5f);
            ImGui.TableHeadersRow();
            for (var index = history.Count - 1; index >= Math.Max(0, history.Count - visibleBids); index--)
            {
                var bid = history[index];
                var timestamp = bid.PlacedAt.ToLocalTime().ToString("MMM d, HH:mm:ss", CultureInfo.CurrentCulture);
                ImGui.TableNextRow();
                ImGui.TableSetColumnIndex(0);
                ImGui.TextWrapped(ListingAuctions.BidderName(bid.BidderId));
                if (!wide) ImGui.TextWrapped(timestamp);
                ImGui.TableSetColumnIndex(1);
                ImGui.TextWrapped(bid.Amount.ToString("N0", CultureInfo.CurrentCulture));
                if (bid.IsBuyNow) ImGui.TextColored(Accent, "Buy Now");
                if (wide)
                {
                    ImGui.TableSetColumnIndex(2);
                    ImGui.TextWrapped(timestamp);
                }
            }
            ImGui.EndTable();
        }
        if (history.Count > visibleBids && ImGui.SmallButton("Show earlier bids"))
            visibleBids += HistoryPage;
    }

    private bool Submit(string id, ListingAuctions auctions, bool buyNow)
    {
        var sale = auctions.GetAuction(id);
        try
        {
            if (buyNow) auctions.BuyNow(id, bidder);
            else
            {
                if (!long.TryParse(amount.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var gil) || gil <= 0)
                {
                    feedback = "Enter a positive whole number of gil.";
                    return false;
                }
                if (sale.BidAmountError(gil) is { } error)
                {
                    feedback = error;
                    return false;
                }
                auctions.PlaceBid(id, bidder, gil);
                amount = SuggestedBid(auctions.GetAuction(id));
            }
            feedback = buyNow ? string.Empty : "Bid accepted.";
            return true;
        }
        catch (InvalidOperationException) when (auctions.GetAuction(id).ClosedAt.HasValue)
        {
            feedback = "Bidding ended before this action arrived.";
            return false;
        }
    }

    private static string SuggestedBid(Auction sale)
    {
        if (sale.HighestBid is not { } leading) return sale.OpeningBid.ToString(CultureInfo.InvariantCulture);
        if (leading.Amount == long.MaxValue || leading.Amount + 1 >= sale.BuyNowPrice) return string.Empty;
        return (leading.Amount + 1).ToString(CultureInfo.InvariantCulture);
    }
}
