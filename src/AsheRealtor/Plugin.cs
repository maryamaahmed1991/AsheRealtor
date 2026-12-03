using Dalamud.Game.Command;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using AsheRealtor.Core;

namespace AsheRealtor;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/asherealtor";
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commands;
    private readonly IClientState client;
    private readonly WindowSystem windows = new("AsheRealtor");
    private readonly RealtorWindow window;
    private readonly IFontHandle priceFont;
    private readonly IFontHandle headingFont;
    private readonly HttpClient paissaHttp;
    private readonly PaissaLotteryService lotteryService;

    public Plugin(IDalamudPluginInterface pluginInterface, ICommandManager commands, IFramework framework,
        IClientState client, IPlayerState player, ICondition conditions, IPluginLog log,
        IDataManager data, ITextureProvider textures)
    {
        this.pluginInterface = pluginInterface;
        this.commands = commands;
        this.client = client;
        var reader = new EstateReader(framework, client, player, conditions);
        var config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        var worldIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var world in data.GetExcelSheet<World>().Where(world => world.IsPublic))
        {
            var name = world.Name.ExtractText();
            if (!string.IsNullOrWhiteSpace(name)) worldIds.TryAdd(name, checked((int)world.RowId));
        }
        var worlds = worldIds.Keys.Concat(DemoCatalogue.Worlds)
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        var atlas = pluginInterface.UiBuilder.FontAtlas;
        priceFont = atlas.NewGameFontHandle(new GameFontStyle(GameFontFamily.Axis, 30) { Bold = true });
        headingFont = atlas.NewGameFontHandle(new GameFontStyle(GameFontFamily.Axis, 21) { Bold = true });
        paissaHttp = new HttpClient(new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = System.Net.DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        });
        lotteryService = new PaissaLotteryService(paissaHttp);
        ImTextureID? GameTexture(string path) => textures.GetFromGame(path).GetWrapOrDefault()?.Handle;
        window = new RealtorWindow(() => framework.RunOnFrameworkThread(reader.Read), config,
            pluginInterface.SavePluginConfig, log, new DistrictMap(data, textures), worlds,
            territoryId => LocalityPictures.TexturePath(territoryId) is { } path ? GameTexture(path) : null,
            GameTexture, DrawHeading, lotteryService, worldIds);
        windows.AddWindow(window);
        commands.AddHandler(Command, new CommandInfo((_, _) => Open())
        {
            HelpMessage = "Browse FC estate listings and housing lotteries, or prepare a handover draft.",
        });
        pluginInterface.UiBuilder.Draw += windows.Draw;
        pluginInterface.UiBuilder.OpenMainUi += Open;
        client.Logout += OnLogout;
        client.Login += window.InvalidateSession;
    }

    private void Open() => window.IsOpen = true;
    private void DrawHeading(string text, bool price)
    {
        using var font = (price ? priceFont : headingFont).Push();
        ImGui.TextWrapped(text);
    }
    private void OnLogout(int type, int code) => window.InvalidateSession();

    public void Dispose()
    {
        client.Login -= window.InvalidateSession;
        client.Logout -= OnLogout;
        pluginInterface.UiBuilder.Draw -= windows.Draw;
        pluginInterface.UiBuilder.OpenMainUi -= Open;
        commands.RemoveHandler(Command);
        windows.RemoveAllWindows();
        window.OnClose();
        lotteryService.Dispose();
        paissaHttp.Dispose();
        headingFont.Dispose();
        priceFont.Dispose();
    }
}
