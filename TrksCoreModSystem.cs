using TrksCore.Api;
using TrksCore.Internal;
using TrksCore.Internal.Ui;
using TrksCore.Internal.Window;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.API.Util;

namespace TrksCore;

/// <summary>Starts everything that the TRKS mods share: start message, update check, popup, list of mods and /op-trks.</summary>
public class TrksCoreModSystem : ModSystem
{
    public const string ModId = "trkscore";

    private const string Name = "core";
    private const string SettingsFileName = "trkscore.json";
    private const string Repository = "https://github.com/TRKS-Collective/trks-core";
    private const string ModDbPage = "";
    private const string DotCommandsKey = "trkscore-dot-commands";

    private SettingsFile<CoreConfig>? settings;
    private UpdateSwitch? updates;
    private ICoreServerAPI? serverApi;
    private PlayerLook? look;

    // Before all mods that use Core, so they find everything ready.
    public override double ExecuteOrder() => -1;

    public override void StartPre(ICoreAPI api)
    {
        // This early, because the other mods write their own files again later.
        if (api is ICoreServerAPI server) settings = new SettingsFile<CoreConfig>(server, Mod.Logger, SettingsFileName, () => OldSettings.Read(server, Mod.Logger));
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        serverApi = api;
        var config = settings!.Current;
        TrksMod.Register(api, Mod, Repository, ModDbPage);
        _ = new ConsoleReport(api, Mod.Logger, config);
        UpdatePopup.Start(api, config);
        ClientMods.Start(api);
        var window = new WindowServer(api, Mod.Logger);
        ChatNames.Start(api, Mod.Logger);
        Api.ChangeMessage.Start(api, config);
        updates = new UpdateSwitch(api, settings, new ModList(api, () => config.JoinMessage), Mod.Logger);

        var commands = new ModCommands(api, Mod, CoreText.Texts, "trks-core", Name);
        window.Register(commands);
        DebugCommand.Register(commands);
        ReloadCommand.Register(commands);
        updates.Register(commands);
        commands.UseSettings(settings, tellPlayers: false); // Only admins notice these.
        settings.Reloaded = (_, _) =>
        {
            updates.Apply();
            return null;
        };
    }

    /// <summary>Only runs for players who installed the mod. Everybody else can join and use the commands.</summary>
    public override void StartClientSide(ICoreClientAPI api)
    {
        ClientMods.Start(api, DotCommandsOf(api));
        UpdatePopup.Start(api);
        _ = new WindowClient(api);
        look = new PlayerLook(api, Mod.Logger);
    }

    /// <summary>For the chat completion in TRKS Essentials.</summary>
    public static DotCommands DotCommandsOf(ICoreClientAPI api) => ObjectCacheUtil.GetOrCreate(api, DotCommandsKey, () => new DotCommands(api));

    public override void Dispose()
    {
        updates?.Dispose();
        look?.Dispose();
        if (serverApi != null) PlayerProtection.Stop(serverApi);
    }
}
