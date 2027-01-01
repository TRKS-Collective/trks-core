using System.Linq;
using TrksCore.Api;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace TrksCore.Internal.Window;

/// <summary>Server part of the TRKS window: collects the mods and their settings, and takes changes from admins.</summary>
internal sealed class WindowServer
{
    public const string ChannelName = "trkscore-window";

    // Nobody wants to click through a longer list, such as all privileges. Those are typed.
    private const int MostChoices = 8;

    private readonly ICoreServerAPI api;
    private readonly ILogger logger;
    private readonly IServerNetworkChannel channel;

    public WindowServer(ICoreServerAPI api, ILogger logger)
    {
        this.api = api;
        this.logger = logger;
        channel = api.Network.RegisterChannel(ChannelName)
            .RegisterMessageType<WindowRequest>()
            .RegisterMessageType<WindowChange>()
            .RegisterMessageType<WindowContent>()
            .SetMessageHandler<WindowRequest>((player, _) => channel!.SendPacket(Collect(player), player))
            .SetMessageHandler<WindowChange>(OnChange);
    }

    /// <summary>"/trks" opens the window, for everybody who does not know the key or has none for it.</summary>
    public void Register(ModCommands commands)
        => commands.Add("window", "trks")
            .WithDescription(CoreText.In(Lang.CurrentLocale, "help-trks"))
            .RequiresPrivilege(Privilege.chat)
            .RequiresPlayer()
            .HandleWith(args =>
            {
                var player = (IServerPlayer)args.Caller.Player!;
                if (!ClientMods.Has(api, player, TrksCoreModSystem.ModId)) return TextCommandResult.Error(CoreText.In(player.LanguageCode, "window-no-client"));
                var content = Collect(player);
                content.Open = true;
                channel.SendPacket(content, player);
                return TextCommandResult.Success();
            });

    // The client hides the settings from everybody else, but a message can come from anywhere.
    private static bool IsAdmin(IServerPlayer player) => player.HasPrivilege(Privilege.controlserver);

    private void OnChange(IServerPlayer player, WindowChange change)
    {
        if (!IsAdmin(player)) return;
        string language = player.LanguageCode;
        var (success, answer) = (false, CoreText.In(language, "window-unknown"));
        if (SettingsList.All(api).TryGetValue(change.ModId ?? "", out var mod)
            && mod.File.Settings.FirstOrDefault(setting => setting.Path == change.Path && SettingValue.CanBeTyped(setting)) is { } found)
        {
            // The newer way to make one does not exist in all versions of the game that Core supports.
#pragma warning disable CS0618
            var caller = new Caller { Player = player };
#pragma warning restore CS0618
            (success, answer) = SettingsList.Change(api, logger, mod.File, found, (change.Value ?? "").Trim(), language, caller);
        }

        // Also after a mistake, so the window goes back to what counts.
        var content = Collect(player);
        content.Answer = Plain(answer);
        content.IsError = !success;
        channel.SendPacket(content, player);
    }

    private WindowContent Collect(IServerPlayer player)
    {
        bool isAdmin = IsAdmin(player);
        var updates = isAdmin ? ModList.FindUpdates(api) : [];
        var content = new WindowContent();
        foreach (var info in ModList.FindInstalled(api).OrderBy(mod => mod.Id == TrksCoreModSystem.ModId).ThenBy(mod => mod.Name))
        {
            var mod = new WindowMod { Id = info.Id, Name = info.Name, Version = info.Version, Update = updates.Find(update => update.ModId == info.Id)?.Newest ?? "" };
            if (isAdmin && SettingsList.All(api).TryGetValue(info.Id, out var entry))
            {
                mod.Settings.AddRange(entry.File.Settings.Where(SettingValue.CanBeTyped).Select(setting => Describe(entry, setting, player.LanguageCode)));
            }
            content.Mods.Add(mod);
        }
        return content;
    }

    private WindowSetting Describe(SettingsList.Entry mod, Setting setting, string language)
    {
        bool isWaiting = mod.File.IsWaiting(setting, out object? next);
        var choices = SettingValue.Choices(api, setting);
        string section = setting.Path.Contains('.') ? setting.Path[..setting.Path.LastIndexOf('.')] : "";
        return new WindowSetting
        {
            Path = setting.Path,
            Text = mod.Texts.In(language, setting.TextKey),
            Kind = setting.Type == typeof(bool) ? WindowSettingKind.Switch : setting.Type != typeof(string) ? WindowSettingKind.Number : choices.Count is > 0 and <= MostChoices ? WindowSettingKind.Choice : WindowSettingKind.Text,
            Value = SettingValue.Raw(isWaiting ? next : mod.File.Get(setting)),
            Choices = choices.Count <= MostChoices ? [.. choices] : [],
            Hint = $"{setting.Path}\n{SettingValue.Allowed(api, language, setting)}\n{CoreText.In(language, "setting-default", SettingValue.Show(setting.Default))}",
            Restart = isWaiting ? CoreText.In(language, "window-waiting", SettingValue.Raw(mod.File.Get(setting))) : setting.NeedsRestart ? CoreText.In(language, "window-restart") : "",
            Section = section == "" ? "" : mod.Texts.Has("section-" + section) ? mod.Texts.In(language, "section-" + section) : section
        };
    }

    // Answers are made for the chat, which reads tags.
    private static string Plain(string text) => text.Replace("&lt;", "<");
}
