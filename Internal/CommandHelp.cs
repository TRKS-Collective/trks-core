using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using TrksCore.Api;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.API.Util;

namespace TrksCore.Internal;

/// <summary>
/// "/help {mod}" or "/help trks {mod}" lists all commands of a mod in the colours of the TRKS chat message, in the language of the player.
/// The main command shows the same list, in case another mod or a new game version changes /help.
/// </summary>
public static class CommandHelp
{
    // Colours of the TRKS logo.
    private const string Orange = "ff9d1c", Violet = "8b3ff0", Cyan = "22c8ff";

    private const string SharedKey = "trkscore-mod-commands";

    /// <summary>One command with the slash, what follows it, and what it does.</summary>
    internal sealed record Entry(string Command, string Syntax, string Text, bool IsForAdmins = false);

    internal static void Start(ModCommands commands)
    {
        All(commands.Api)[commands.Info.ModID!] = commands;
        commands.Root.HandleWith(args => TextCommandResult.Success(Describe(commands, args.Caller)));

        // The game has no way to add a topic to /help, so its handler gets a small one in front that only takes this topic.
        var help = commands.Api.ChatCommands.Get("help");
        if (help == null || AccessTools.Field(help.GetType(), "handler")?.GetValue(help) is not OnCommandDelegate original)
        {
            commands.Logger.Warning("\"/help {0}\" is not available in this game version, use /{1} instead.", commands.Name, commands.Main);
            return;
        }
        help.HandleWith(args =>
        {
            string? topic = (args[0] as string)?.ToLowerInvariant();
            if (topic == "trks" && args.Parsers.Count > 1 && args[1] is string mod) topic = mod.ToLowerInvariant(); // "/help trks guilds"
            return topic == commands.Name || topic == commands.Main ? TextCommandResult.Success(Describe(commands, args.Caller)) : original(args);
        });
    }

    /// <summary>The first line of a list.</summary>
    public static string Title(string text) => Colored(Orange, $"<strong>{text}</strong>");

    /// <param name="command">Without the slash.</param>
    /// <param name="syntax">Saved without braces, because they have a meaning in language files.</param>
    public static string Line(string command, string syntax, string description)
    {
        // The game drops a space that stands alone between two tags, so spaces are inside of one.
        string arguments = string.Concat(syntax.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Select(word => $" {{{word}}}"));
        return $"\r\n{Colored(Violet, "<strong>»</strong>")}{Colored(Orange, $"<strong> /{command}</strong>")}{(arguments == "" ? "" : Colored(Cyan, arguments + " "))} {description}";
    }

    /// <summary>One line for a setting and its value.</summary>
    internal static string ValueLine(string name, string value, string description)
        => $"\r\n{Colored(Violet, "<strong>»</strong>")}{Colored(Orange, $"<strong> {name}</strong>")}{Colored(Cyan, $" = {value} ")} {description}";

    internal static string LastLine(string text) => "\r\n" + Colored(Orange, text);

    /// <summary>The server console shows tags as text and cannot write braces.</summary>
    public static string For(Caller caller, string text)
        => caller.Player != null ? text : Regex.Replace(text, "<[^>]+>", "").Replace('{', '[').Replace('}', ']');

    /// <summary>The commands of a mod that somebody may use, for the TRKS window.</summary>
    internal static List<Entry> Find(ICoreServerAPI api, string modId, Caller caller)
    {
        if (!All(api).TryGetValue(modId, out var commands)) return [];
        string language = CoreText.LanguageOf(caller);
        var found = new List<Entry>();
        foreach (var line in Available(commands, caller))
            found.Add(new("/" + (commands.Owns(line.Short) ? line.Short : line.Long), Arguments(commands.Texts.In(language, "syntax-" + line.TextKey)), commands.Texts.In(language, "help-" + line.TextKey)));
        if (MayUseAdminCommands(commands, caller))
            found.AddRange(commands.AdminHelp.Select(line => new Entry($"/{AdminCommands.Command} {line.Area}", Arguments(line.Syntax(language)), line.Text(language), IsForAdmins: true)));
        return found;
    }

    internal static ModCommands? Of(ICoreServerAPI api, string modId) => All(api).GetValueOrDefault(modId);

    // A long list of words needs spaces, or it does not fit into a line.
    private static string Arguments(string syntax) => syntax.Replace("|", " | ");

    private static Dictionary<string, ModCommands> All(ICoreServerAPI api) => ObjectCacheUtil.GetOrCreate(api, SharedKey, () => new Dictionary<string, ModCommands>());

    private static IEnumerable<ModCommands.HelpLine> Available(ModCommands commands, Caller caller) => commands.Help.Where(line =>
    {
        string[] words = line.Long.Split(' ');
        var command = words.Length > 1 ? commands.Get(words[1]) : commands.Root;
        return command?.IsAvailableTo(caller) == true;
    });

    private static bool MayUseAdminCommands(ModCommands commands, Caller caller) => commands.Api.ChatCommands.Get(AdminCommands.Command)?.IsAvailableTo(caller) == true;

    private static string Describe(ModCommands commands, Caller caller)
    {
        string language = CoreText.LanguageOf(caller);
        string Text(string key) => commands.Texts.In(language, key);

        var text = new StringBuilder($"{Title(commands.Info.Name!)}{Colored(Cyan, " v" + commands.Info.Version)}");
        string? example = null;
        foreach (var line in Available(commands, caller))
        {
            bool isShort = commands.Owns(line.Short);
            text.Append(Line(isShort ? line.Short : line.Long, Text("syntax-" + line.TextKey), Text("help-" + line.TextKey)));
            if (isShort) example ??= CoreText.In(language, "help-long", line.SameAsShort, line.Short);
        }
        if (MayUseAdminCommands(commands, caller))
        {
            foreach (var line in commands.AdminHelp) text.Append(Line($"{AdminCommands.Command} {line.Area}", line.Syntax(language), line.Text(language)));
        }
        if (example != null) text.Append("\r\n").Append(Colored(Orange, example));
        if (commands.Texts.Has("help-keys")) text.Append("\r\n").Append(Colored(Orange, Text("help-keys")));
        return For(caller, text.ToString());
    }

    private static string Colored(string color, string text) => $"<font color=\"#{color}\">{text}</font>";
}
