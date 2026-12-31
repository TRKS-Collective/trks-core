using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using TrksCore.Api;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace TrksCore.Internal;

/// <summary>
/// "/op-trks {mod} {setting} {value}" changes a setting while the server runs. Without a value it explains the setting, and
/// "/op-trks {mod}" lists all of them. A mod can have more commands in the same place, such as "/op-trks guilds list".
/// </summary>
internal sealed class SettingsCommand
{
    private static readonly ConditionalWeakTable<IChatCommand, SettingsCommand> ByCommand = new();

    private readonly ModCommands commands;
    private readonly ISettingsFile file;
    private readonly List<Setting> settings;

    private SettingsCommand(ModCommands commands, ISettingsFile file, IEnumerable<Setting> settings)
    {
        this.commands = commands;
        this.file = file;
        this.settings = settings.ToList();
    }

    /// <returns>Null if the command has no settings.</returns>
    public static SettingsCommand? Of(IChatCommand command) => ByCommand.TryGetValue(command, out var found) ? found : null;

    /// <returns>False if a mod of somebody else owns /op-trks.</returns>
    public static bool Add(ModCommands commands, ISettingsFile file)
    {
        var api = commands.Api;
        string area = commands.Name;
        bool isNew = !AdminCommands.Has(api, area);
        var command = AdminCommands.Add(api, commands.Logger, area, language => new(Syntax(language), CoreText.In(language, "help-op-settings")), (_, _) => []);
        if (command == null) return false;

        // A command of the mod with the same name stays what it is.
        var taken = command.AllSubcommands.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var own = new SettingsCommand(commands, file, file.Settings.Where(setting => SettingValue.CanBeTyped(setting) && !taken.Contains(setting.Path)));
        ByCommand.AddOrUpdate(command, own);
        AdminCommands.AddWords(api, area, own.Suggest);
        if (isNew)
        {
            command.WithDescription(CoreText.In(Lang.CurrentLocale, "help-op-settings")).RequiresPrivilege(Privilege.controlserver);
            AdminCommands.ListSubcommands(command, area, (_, _) => "");
        }
        foreach (var (name, setting) in own.settings.Select(setting => (Name: setting.Path, Setting: (Setting?)setting)).Concat(own.ShortNames(taken)))
        {
            command.BeginSubCommand(name)
                .WithDescription(setting == null ? own.Which(Lang.CurrentLocale, name) : commands.Texts.Local(setting.TextKey))
                .RequiresPrivilege(Privilege.controlserver)
                .WithArgs(api.ChatCommands.Parsers.OptionalAll("value"))
                .HandleWith(args => setting == null ? TextCommandResult.Error(own.Which(CoreText.LanguageOf(args.Caller), name)) : own.Handle(setting, args))
                .EndSubCommand();
        }
        return true;
    }

    public static string Syntax(string language) => CoreText.In(language, "syntax-op-settings");

    public bool Owns(string subcommand) => FindAll(subcommand).Count > 0;

    /// <summary>"MaxHomes" for "Homes.MaxHomes". Without a setting if more than one section has the name.</summary>
    private IEnumerable<(string Name, Setting? Setting)> ShortNames(HashSet<string> taken)
        => settings.Where(setting => setting.Path.Contains('.'))
            .GroupBy(setting => setting.Path[(setting.Path.LastIndexOf('.') + 1)..], StringComparer.OrdinalIgnoreCase)
            .Where(group => !taken.Contains(group.Key) && !settings.Exists(setting => setting.Path.Equals(group.Key, StringComparison.OrdinalIgnoreCase)))
            .Select(group => (group.Key, group.Count() == 1 ? group.First() : null));

    /// <summary>One line for each setting with its value, then how to change them.</summary>
    public void Describe(StringBuilder text, string language)
    {
        foreach (var setting in settings) text.Append(CommandHelp.ValueLine(setting.Path, SettingValue.Show(file.Get(setting)), commands.Texts.In(language, setting.TextKey)));
        text.Append(CommandHelp.LastLine(CoreText.In(language, "setting-how", $"/{AdminCommands.Command} {commands.Name}")));
    }

    private string Which(string language, string name) => CoreText.In(language, "setting-which", string.Join(", ", FindAll(name).Select(setting => setting.Path)));

    /// <param name="name">The path, or the short name.</param>
    private List<Setting> FindAll(string name)
    {
        var found = settings.FindAll(setting => setting.Path.Equals(name, StringComparison.OrdinalIgnoreCase));
        return found.Count > 0 ? found : settings.FindAll(setting => setting.Path.EndsWith("." + name, StringComparison.OrdinalIgnoreCase));
    }

    private IEnumerable<KeyValuePair<string, string>> Suggest(IServerPlayer player, string[] arguments)
    {
        if (arguments.Length == 0) return settings.Select(setting => KeyValuePair.Create(setting.Path, commands.Texts.For(player, setting.TextKey)));
        return arguments.Length == 1 && FindAll(arguments[0]) is [var found] ? SettingValue.Words(commands.Api, found).Select(word => KeyValuePair.Create(word, "")) : [];
    }

    private TextCommandResult Handle(Setting setting, TextCommandCallingArgs args)
    {
        string language = CoreText.LanguageOf(args.Caller);
        string word = args.Parsers[0].IsMissing ? "" : (args[0] as string ?? "").Trim();
        if (word == "") return TextCommandResult.Success(Explain(setting, language));
        if (!SettingValue.TryRead(commands.Api, setting, word, out object? value))
        {
            return TextCommandResult.Error($"{CoreText.In(language, "setting-wrong", setting.Path)}\n{SettingValue.Allowed(commands.Api, language, setting)}");
        }

        using var by = ChangeMessage.By(commands.Api, args.Caller);
        var (success, text) = file.Change(language, setting, value);
        if (!success) return TextCommandResult.Error(text);
        commands.Logger.Audit("{0} set {1} to {2}.", args.Caller.GetName(), setting.Path, SettingValue.Show(value));
        return TextCommandResult.Success(text);
    }

    private string Explain(Setting setting, string language)
    {
        var lines = new List<string> { $"{setting.Path} = {SettingValue.Show(file.Get(setting))}", commands.Texts.In(language, setting.TextKey) };
        if (file.IsWaiting(setting, out object? next)) lines.Add(CoreText.In(language, "setting-next", SettingValue.Show(next)));
        else if (setting.NeedsRestart) lines.Add(CoreText.In(language, "setting-restart"));
        lines.Add(SettingValue.Allowed(commands.Api, language, setting));
        lines.Add(CoreText.In(language, "setting-default", SettingValue.Show(setting.Default)));
        return string.Join('\n', lines);
    }
}
