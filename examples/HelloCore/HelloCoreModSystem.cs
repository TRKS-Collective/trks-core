using TrksCore.Api;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace HelloCore;

/// <summary>The settings in ModConfig/hellocore.json. Each value needs a text "setting-{name}".</summary>
public class HelloConfig
{
    [SettingRange(1, 48)]
    public int Radius { get; set; } = 8;

    // Only read at the start, so a reload tells the admin that it needs a restart.
    [NeedsRestart]
    public bool GreetOnJoin { get; set; } = true;
}

public class HelloCoreModSystem : ModSystem
{
    private static readonly ModTexts Texts = new("hellocore");

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Server;

    public override void StartServerSide(ICoreServerAPI api)
    {
        var settings = new SettingsFile<HelloConfig>(api, Mod.Logger, "hellocore.json");
        var teleport = new SafeTeleport(api);

        // "/hellocore" and "/help hello" list everything that is added here.
        var commands = new ModCommands(api, Mod, Texts, main: "hellocore", name: "hello");
        commands.UseSettings(settings); // adds "/op-trks reload hello"

        // "/hellocore spawn", and "/hellospawn" if no other mod has that name.
        commands.Add("spawn", "hellospawn")
            .WithDescription(Texts.Local("help-hellospawn"))
            .RequiresPrivilege(Privilege.chat)
            .RequiresPlayer()
            .HandleWith(args =>
            {
                var player = (IServerPlayer)args.Caller.Player!;
                var spawn = api.World.DefaultSpawnPosition.XYZ;
                teleport.Start(player, spawn, settings.Current.Radius, result =>
                    Texts.Tell(player, result == TeleportResult.NoSafePlace ? "spawn-failed" : "spawn-done"));
                return TextCommandResult.Success();
            });

        // "/op-trks debug hello" shows the greeting on demand.
        DebugCommand.Add(api, Texts, "hello", "debug-hello", (player, language) =>
        {
            foreach (var receiver in DebugCommand.Receivers(api, player))
                receiver.SendMessage(GlobalConstants.GeneralChatGroup, DebugCommand.Mark + Texts.For(receiver, "greeting", receiver.PlayerName), EnumChatType.Notification);
            return (true, Texts.In(language, "debug-hello-done"));
        });

        if (settings.Current.GreetOnJoin) api.Event.PlayerNowPlaying += player => Texts.Tell(player, "greeting", player.PlayerName);
    }
}
