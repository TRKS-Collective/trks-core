using System.Collections.Generic;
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
            DescribeMod(mod, player);
            if (isAdmin) mod.Rights.AddRange(CommandRights.Find(api, info.Id, player).Select(entry => new WindowLine { Name = entry.Command, Syntax = entry.LongForm, Text = entry.Text, Who = WhoHas(entry.Privilege, player.LanguageCode), IsForAdmins = entry.IsForAdmins }));
            content.Mods.Add(mod);
        }
        return content;
    }

    // The texts are optional: about, and tip-1, tip-1-text, tip-1-key, tip-2 and so on.
    private void DescribeMod(WindowMod mod, IServerPlayer player)
    {
        var texts = mod.Id == TrksCoreModSystem.ModId ? CoreText.Texts : new ModTexts(mod.Id);
        if (texts.Has("about")) mod.About = texts.For(player, "about");
        for (int i = 1; texts.Has($"tip-{i}"); i++) mod.Tips.Add(new WindowLine { Name = texts.For(player, $"tip-{i}"), Text = texts.For(player, $"tip-{i}-text"), Hotkey = texts.Has($"tip-{i}-key") ? texts.For(player, $"tip-{i}-key") : "" });
        mod.Commands.AddRange(CommandHelp.Find(api, mod.Id, Caller.FromPlayer(player)).Select(entry => new WindowLine { Name = entry.Command, Syntax = entry.Syntax, Text = entry.Text, IsForAdmins = entry.IsForAdmins }));
    }

    private WindowSetting Describe(SettingsList.Entry mod, Setting setting, string language)
    {
        bool isWaiting = mod.File.IsWaiting(setting, out object? next);
        string value = SettingValue.Raw(isWaiting ? next : mod.File.Get(setting)), standard = SettingValue.Raw(setting.Default);
        // Hardly anybody knows all privileges, so the window only offers the ones that make sense. The command takes all of them.
        IReadOnlyList<string> choices = setting.IsPrivilege ? [.. new[] { Privilege.chat, Privilege.controlserver, standard, value }.Distinct()] : SettingValue.Choices(api, setting);
        string NameOf(string word)
        {
            if (setting.Type == typeof(bool)) return CoreText.In(language, word == "true" ? "window-on" : "window-off");
            string key = $"choice-{setting.Path}-{word}";
            if (mod.Texts.Has(key)) return mod.Texts.In(language, key);
            if (!setting.IsPrivilege) return word;
            return WhoHas(word, language);
        }
        string section = setting.Path.Contains('.') ? setting.Path[..setting.Path.LastIndexOf('.')] : "";
        return new WindowSetting
        {
            Path = setting.Path,
            Text = mod.Texts.In(language, mod.Texts.Has("about-" + setting.Path) ? "about-" + setting.Path : setting.TextKey),
            Kind = setting.Type == typeof(bool) ? WindowSettingKind.Switch : setting.Type != typeof(string) ? WindowSettingKind.Number : choices.Count is > 0 and <= MostChoices ? WindowSettingKind.Choice : WindowSettingKind.Text,
            Value = value,
            Choices = choices.Count <= MostChoices ? [.. choices] : [],
            ChoiceNames = choices.Count <= MostChoices ? [.. choices.Select(NameOf)] : [],
            Name = mod.Texts.Has("name-" + setting.Path) ? mod.Texts.In(language, "name-" + setting.Path) : "",
            Group = setting.Group == "" ? "" : mod.Texts.In(language, "group-" + setting.Group),
            Unit = mod.Texts.Has("unit-" + setting.Path) ? mod.Texts.In(language, "unit-" + setting.Path) : "",
            Hint = string.Join("  ·  ", new[]
            {
                CoreText.In(language, "window-standard", standard == "" ? "–" : NameOf(standard)),
                choices.Count > 0 || setting.Type == typeof(bool) ? "" : SettingValue.Allowed(api, language, setting)
            }.Where(part => part != "")),
            IsWaiting = isWaiting,
            IsPrivilege = setting.IsPrivilege,
            Restart = isWaiting ? CoreText.In(language, "window-waiting", SettingValue.Raw(mod.File.Get(setting))) : setting.NeedsRestart ? CoreText.In(language, "window-restart") : "",
            Section = section == "" ? "" : mod.Texts.Has("section-" + section) ? mod.Texts.In(language, "section-" + section) : section
        };
    }

    /// <summary>Who has a privilege, in words.</summary>
    private static string WhoHas(string privilege, string language)
        => CoreText.Texts.Has("choice-privilege-" + privilege) ? CoreText.In(language, "choice-privilege-" + privilege) : CoreText.In(language, "choice-privilege", privilege);

    // Answers are made for the chat, which reads tags.
    private static string Plain(string text) => text.Replace("&lt;", "<");
}
