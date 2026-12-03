using System.Numerics;
using AsheRealtor.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using static AsheRealtor.RealtorStyle;

namespace AsheRealtor;

internal sealed class ListingDetails(ListingGallery gallery, ListingAuctions? auctions, Action<string, bool>? heading)
{
    private readonly ListingAuctionPanel auctionPanel = new();
    private static float Px(float value) => value * ImGuiHelpers.GlobalScale;

    public void Draw(PropertyListing listing)
    {
        ImGui.PushID(listing.Id);
        try
        {
            gallery.Draw(listing);
            ImGui.Dummy(new Vector2(0, Px(4)));
            var summary = auctions?.Summary(listing.Id);
            var width = ImGui.GetContentRegionAvail().X;
            if (width >= Px(720) && ImGui.BeginTable("##Summary", 2,
                    ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.NoSavedSettings | ImGuiTableFlags.PadOuterX))
            {
                ImGui.TableSetupColumn("Property", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableSetupColumn("Terms", ImGuiTableColumnFlags.WidthFixed, Math.Clamp(width * .30f, Px(247), Px(330)));
                ImGui.TableNextRow();
                ImGui.TableSetColumnIndex(1);
                ImGui.TableSetBgColor(ImGuiTableBgTarget.CellBg, ImGui.GetColorU32(Surface));
                ImGui.Indent(Px(8));
                DrawTerms(listing, summary);
                ImGui.Unindent(Px(8));
                ImGui.TableSetColumnIndex(0);
                DrawProperty(listing, summary);
                DrawDescription(listing);
                ImGui.EndTable();
            }
            else
            {
                DrawProperty(listing, summary);
                SectionBreak();
                DrawTerms(listing, summary);
                DrawDescription(listing);
            }
            if (auctions is not null)
            {
                SectionBreak();
                Heading("Bid history");
                ImGui.SameLine();
                var count = auctions.GetAuction(listing.Id).History.Count;
                ImGui.TextColored(Secondary, count == 1 ? "1 bid" : $"{count} bids");
                auctionPanel.DrawHistory(listing, auctions);
            }
            ImGui.Spacing();
        }
        finally { ImGui.PopID(); }
    }

    private void DrawDescription(PropertyListing listing)
    {
        SectionBreak();
        Heading("Description");
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + Math.Min(ImGui.GetContentRegionAvail().X, Px(720)));
        ImGui.TextUnformatted(listing.Summary);
        ImGui.PopTextWrapPos();
    }

    private void DrawProperty(PropertyListing listing, AuctionListingSummary? summary)
    {
        ImGui.TextColored(Accent, summary is { } sale ? PriceCaption(sale) : "Rental price");
        Heading($"{summary?.PriceGil ?? listing.PriceGil:N0} gil", price: true);
        Heading(listing.Title);
        ImGui.TextWrapped(listing.Address);
        ImGui.Spacing();
        gallery.DrawFeatures(listing);
    }

    internal static string PriceCaption(AuctionListingSummary sale) => sale.State switch
    {
        AuctionListingState.BoughtNow => "Buy Now price",
        AuctionListingState.Won => "Winning bid",
        _ when sale.BidCount == 0 => "Opening bid",
        _ => "Current bid",
    };

    private void DrawTerms(PropertyListing listing, AuctionListingSummary? summary)
    {
        ImGui.Spacing();
        if (summary is { } sale && auctions is not null)
        {
            ImGui.TextColored(Accent, sale.IsOpen ? "Time remaining" : "Auction outcome");
            Heading(sale.IsOpen ? sale.Countdown : sale.StatusLabel);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(sale.EndsAt.ToLocalTime().ToString("f"));
            var field = new Vector4(.20f, .24f, .28f, 1);
            ImGui.PushStyleColor(ImGuiCol.FrameBg, field);
            ImGui.PushStyleColor(ImGuiCol.Button, field);
            ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(.39f, .45f, .50f, 1));
            ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, Px(1));
            try { auctionPanel.DrawActions(listing, auctions); }
            finally
            {
                ImGui.PopStyleVar();
                ImGui.PopStyleColor(3);
            }
        }
        else
        {
            ImGui.TextColored(Accent, "Rental term");
            Heading($"{listing.RentalDays} days");
            ImGui.TextWrapped("The listed price covers the full term.");
        }
        ImGui.Spacing();
    }

    private void Heading(string text, bool price = false)
    {
        if (heading is not null)
        {
            heading(text, price);
            return;
        }
        ImGui.SetWindowFontScale(price ? 1.75f : 1.25f);
        try { ImGui.TextWrapped(text); }
        finally { ImGui.SetWindowFontScale(1); }
    }

    private static void SectionBreak()
    {
        ImGui.Dummy(new Vector2(0, Px(4)));
        ImGui.Separator();
        ImGui.Spacing();
    }
}
