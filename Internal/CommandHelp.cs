using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using TrksCore.Api;
using Vintagestory.API.Common;

namespace TrksCore.Internal;

/// <summary>
/// "/help {mod}" lists all commands of a mod in the colours of the TRKS chat message, in the language of the player.
/// The main command shows the same list, in case another mod or a new game version changes /help.
/// </summary>
public static class CommandHelp
{
    // Colours of the TRKS logo.
    private const string Orange = "ff9d1c", Violet = "8b3ff0", Cyan = "22c8ff";

    internal static void Start(ModCommands commands)
    {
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

    private static string Describe(ModCommands commands, Caller caller)
    {
        string language = CoreText.LanguageOf(caller);
        string Text(string key) => commands.Texts.In(language, key);

        var text = new StringBuilder($"{Title(commands.Info.Name!)}{Colored(Cyan, " v" + commands.Info.Version)}");
        string? example = null;
        foreach (var line in commands.Help)
        {
            string[] words = line.Long.Split(' ');
            var command = words.Length > 1 ? commands.Get(words[1]) : commands.Root;
            if (command?.IsAvailableTo(caller) != true) continue;
            bool isShort = commands.Owns(line.Short);
            text.Append(Line(isShort ? line.Short : line.Long, Text("syntax-" + line.TextKey), Text("help-" + line.TextKey)));
            if (isShort) example ??= CoreText.In(language, "help-long", line.SameAsShort, line.Short);
        }
        if (commands.Api.ChatCommands.Get(AdminCommands.Command)?.IsAvailableTo(caller) == true)
        {
            foreach (var line in commands.AdminHelp) text.Append(Line($"{AdminCommands.Command} {line.Area}", line.Syntax(language), line.Text(language)));
        }
        if (example != null) text.Append("\r\n").Append(Colored(Orange, example));
        if (commands.Texts.Has("help-keys")) text.Append("\r\n").Append(Colored(Orange, Text("help-keys")));
        return For(caller, text.ToString());
    }

    private static string Colored(string color, string text) => $"<font color=\"#{color}\">{text}</font>";
}
