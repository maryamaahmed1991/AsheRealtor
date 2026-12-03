using System.Globalization;
using System.Numerics;
using AsheRealtor.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;

namespace AsheRealtor;

internal sealed class RealtorWindow : Window
{
    private readonly Func<Task<EstateSnapshot>> read;
    private readonly Action<Configuration> save;
    private readonly IPluginLog log;
    private readonly Lazy<MarketBrowser> buy;
    private readonly MarketBrowser rent;
    private readonly LotteryMarket lottery;
    private readonly Action<string, bool>? heading;
    private string? activePseudonym;
    private string pseudonymInput = string.Empty;
    private string pseudonymMessage = string.Empty;
    private bool showLottery;
    private Configuration config;
    private AuctionPreview preview = new();
    private EstateSnapshot? observation;
    private PendingCheck? pending;
    private int session;
    private int displayedSession = -1;
    private string? editingKey;
    private string opening = string.Empty;
    private string buyNow = string.Empty;
    private string message = string.Empty;
    private string checkedAt = string.Empty;

    public RealtorWindow(Func<Task<EstateSnapshot>> read, Configuration config, Action<Configuration> save, IPluginLog log,
        DistrictMap map, IReadOnlyList<string> worlds, Func<int, ImTextureID?>? districtPicture = null,
        Func<string, ImTextureID?>? galleryTexture = null, Action<string, bool>? heading = null,
        PaissaLotteryService? lotteryService = null, IReadOnlyDictionary<string, int>? worldIds = null)
        : base("Ashe's Realtor###AsheRealtorMarket")
    {
        this.read = read;
        this.config = config;
        this.save = save;
        this.log = log;
        this.heading = heading;
        if (MarketPseudonym.TryRead(config.Pseudonym, out var storedName))
            activePseudonym = storedName;
        var ownerFilters = new MarketFilters(worlds, owner: true);
        buy = new(() => new MarketBrowser(ListingMode.Buy, map, ownerFilters, districtPicture, galleryTexture, heading, () => activePseudonym!));
        rent = new MarketBrowser(ListingMode.Rent, map, new MarketFilters(worlds), districtPicture, galleryTexture, heading);
        lottery = new LotteryMarket(map, worlds, ownerFilters, worldIds, lotteryService, heading);
        Size = new Vector2(1040, 690);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(310, 250),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public void InvalidateSession() => Interlocked.Increment(ref session);
    public override void OnOpen() => InvalidateSession();
    public override void OnClose() => lottery.Deactivate();

    // The native window frame is drawn between these hooks. Keep layout variables
    // inside Draw so Dalamud can independently manage its per-window opacity.
    public override void PreDraw() => RealtorStyle.PushColors();
    public override void PostDraw() => RealtorStyle.PopColors();

    public override void Draw()
    {
        using var style = RealtorStyle.PushLayout();
        if (activePseudonym is null)
        {
            DrawPseudonymSetup();
            return;
        }
        var currentSession = Volatile.Read(ref session);
        if (displayedSession != currentSession)
        {
            displayedSession = currentSession;
            observation = null;
            editingKey = null;
            opening = buyNow = checkedAt = message = string.Empty;
            preview = new AuctionPreview();
        }
        FinishCheck();
        if (!ImGui.BeginTabBar("##RealtorTabs"))
            return;
        var buying = RealtorStyle.BeginTab("Buy");
        if (buying)
        {
            if (RealtorStyle.Choice("For Sale by Owner", !showLottery)) showLottery = false;
            var secondWidth = ImGui.CalcTextSize("Housing Lottery").X + 2 * ImGui.GetStyle().FramePadding.X;
            if (ImGui.GetItemRectMax().X + ImGui.GetStyle().ItemSpacing.X + secondWidth <=
                ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X)
                ImGui.SameLine();
            if (RealtorStyle.Choice("Housing Lottery", showLottery)) showLottery = true;
            if (showLottery) lottery.Draw();
            else buy.Value.Draw();
            ImGui.EndTabItem();
        }
        if (!buying || !showLottery) lottery.Deactivate();
        if (RealtorStyle.BeginTab("Rent"))
        {
            rent.Draw();
            ImGui.EndTabItem();
        }
        if (RealtorStyle.BeginTab("Sell"))
        {
            DrawSell();
            ImGui.EndTabItem();
        }
        ImGui.EndTabBar();
    }

    private void DrawPseudonymSetup()
    {
        ImGui.Spacing();
        if (heading is null) ImGui.TextUnformatted("Choose your pseudonym");
        else heading("Choose your pseudonym", true);
        ImGui.TextWrapped("This is the name you'll use on listings and bids. Pick a fresh name if you want to keep your character and FC private.");
        ImGui.Spacing();
        ImGui.TextUnformatted("Pseudonym");
        ImGui.SetNextItemWidth(Math.Min(ImGui.GetContentRegionAvail().X, ImGui.GetFontSize() * 24));
        if (ImGui.InputTextWithHint("##pseudonym", "Your marketplace name", ref pseudonymInput, 256))
            pseudonymMessage = string.Empty;
        if (RealtorStyle.PrimaryButton("Save pseudonym"))
        {
            if (!MarketPseudonym.TryRead(pseudonymInput, out var name))
                pseudonymMessage = MarketPseudonym.Guidance;
            else
            {
                var updated = config with { Pseudonym = name };
                try
                {
                    save(updated);
                    config = updated;
                    activePseudonym = name;
                }
                catch (Exception e)
                {
                    log.Warning(e, "Could not save the marketplace pseudonym.");
                    pseudonymMessage = "Couldn't save your pseudonym on this client. Please try again.";
                }
            }
        }
        if (pseudonymMessage.Length > 0) ImGui.TextWrapped(pseudonymMessage);
    }

    private void DrawSell()
    {
        if (!ImGui.BeginTabBar("##SellerTools"))
            return;
        if (RealtorStyle.BeginTab("FC listing draft"))
        {
            if (pending is null && observation is null && message.Length == 0)
                StartCheck();
            DrawDraft();
            ImGui.EndTabItem();
        }
        if (RealtorStyle.BeginTab("Auction preview"))
        {
            if (opening.Length == 0 && buyNow.Length == 0)
                preview.Draw(100, 500);
            else if (DraftPrices.TryRead(opening, buyNow, out var prices, out var feedback))
                preview.Draw(prices.OpeningGil, prices.BuyNowGil);
            else
                ImGui.TextWrapped(feedback);
            ImGui.EndTabItem();
        }
        ImGui.EndTabBar();
    }

    private void DrawDraft()
    {
        ImGui.Spacing();
        ImGui.TextWrapped($"Listing as {activePseudonym}");
        ImGui.TextUnformatted("Private estate verification");
        ImGui.TextWrapped(observation?.FreeCompany?.ToString() ?? "FC estate");
        if (checkedAt.Length > 0)
            ImGui.TextDisabled($"Last checked {checkedAt}");
        if (observation is not null)
            ImGui.TextWrapped(observation.Status);
        ImGui.BeginDisabled(pending is not null);
        if (ImGui.Button("Check FC estate"))
            StartCheck();
        ImGui.EndDisabled();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.BeginDisabled(pending?.Prices is not null);
        ImGui.TextUnformatted("Opening bid (gil)");
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputTextWithHint("##opening", "Whole gil", ref opening, 32))
            message = string.Empty;
        ImGui.TextUnformatted("Buy Now (gil, optional)");
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputTextWithHint("##buyNow", "Leave blank for bids only", ref buyNow, 32))
            message = string.Empty;
        ImGui.EndDisabled();

        ImGui.BeginDisabled(pending is not null || editingKey is null);
        if (RealtorStyle.PrimaryButton("Save local draft"))
        {
            if (DraftPrices.TryRead(opening, buyNow, out var terms, out var feedback))
                StartCheck(terms);
            else
                message = feedback;
        }
        ImGui.EndDisabled();
        if (pending is not null)
            ImGui.TextWrapped("Checking estate and FC master…");
        else if (message.Length > 0)
            ImGui.TextWrapped(message);
    }

    private void StartCheck(DraftPrices? prices = null)
    {
        message = string.Empty;
        pending = new PendingCheck(read(), displayedSession, editingKey, prices);
    }

    private void FinishCheck()
    {
        if (pending is not { ReadTask.IsCompleted: true } check)
            return;
        pending = null;
        try
        {
            var result = check.ReadTask.GetAwaiter().GetResult();
            if (check.Session != Volatile.Read(ref session))
                return;
            observation = result;
            checkedAt = DateTimeOffset.Now.ToString("T", CultureInfo.CurrentCulture);
            var key = GetDraftKey(result);
            if (editingKey != key)
            {
                editingKey = key;
                if (key is not null && config.Drafts.TryGetValue(key, out var draft))
                {
                    opening = draft.OpeningGil.ToString(CultureInfo.InvariantCulture);
                    buyNow = draft.BuyNowGil?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                    message = "Loaded your saved draft.";
                }
                else if (check.Key is not null)
                {
                    opening = buyNow = string.Empty;
                }
            }
            if (check.Prices is null)
                return;
            if (key is null || key != check.Key)
            {
                message = "The seller or estate check changed. Review the estate before saving.";
                return;
            }
            // Keep the previous draft in memory if saving the replacement fails.
            var updated = config with { Drafts = new(config.Drafts) { [key] = check.Prices } };
            save(updated);
            config = updated;
            message = "Draft saved on this client.";
        }
        catch (Exception e)
        {
            if (check.Session != Volatile.Read(ref session))
                return;
            observation = null;
            editingKey = null;
            checkedAt = string.Empty;
            log.Warning(e, "FC listing draft check or save failed.");
            message = "The check or save failed. Retry the estate check. Details are in the Dalamud log.";
        }
    }

    private static string? GetDraftKey(EstateSnapshot result) =>
        result is { Authority: EstateAuthority.MasterObserved, ContentId: > 0, CompanyId: > 0, FreeCompany: { } estate }
            ? FormattableString.Invariant($"{result.ContentId:X16}/{result.CompanyId:X16}/{estate.WorldId}/{estate.TerritoryTypeId}/{estate.Ward}/{estate.Plot}")
            : null;

    private sealed record PendingCheck(Task<EstateSnapshot> ReadTask, int Session, string? Key, DraftPrices? Prices);
}
