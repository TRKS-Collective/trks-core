using System;
using System.Collections.Generic;
using System.Linq;
using TrksCore.Api;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.Common;

namespace TrksCore.Internal;

/// <summary>Lists every command of a mod with all its parts and who may use it, for admins in the TRKS window.</summary>
internal static class CommandRights
{
    /// <param name="Command">With the slash, as short as possible.</param>
    /// <param name="LongForm">The form that works even if another mod has the short name, or "" if it is the same.</param>
    /// <param name="Privilege">What a player needs for it.</param>
    internal sealed record Entry(string Command, string LongForm, string Text, string Privilege, bool IsForAdmins);

    public static List<Entry> Find(ICoreServerAPI api, string modId, IServerPlayer player)
    {
        if (CommandHelp.Of(api, modId) is not { } commands) return [];
        var found = new List<Entry>();
        string language = player.LanguageCode, main = commands.Main;

        var line = commands.Help.FirstOrDefault(line => line.Long == main);
        string shortMain = line != null && commands.Owns(line.Short) ? line.Short : commands.Owns(commands.Name) ? commands.Name : main;
        Add(shortMain, main, commands.Texts.In(language, line == null ? "help-description" : "help-" + line.TextKey), commands.Root, isForAdmins: false);
        AddParts(commands.Root, shortMain, main, []);

        foreach (var admin in commands.AdminHelp)
        {
            if (PartOf(api.ChatCommands.Get(AdminCommands.Command), admin.Area.Split(' ')) is not { } command) continue;
            string name = $"{AdminCommands.Command} {admin.Area}", syntax = admin.Syntax(language);
            Add(name + string.Concat(syntax.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => $" {{{word}}}")), name, admin.Text(language), command, isForAdmins: true);
        }
        if (commands.AdminHelp.Any(line => line.Area == commands.Name) && PartOf(api.ChatCommands.Get(AdminCommands.Command), [commands.Name]) is { } own) AddAdminParts(own, $"{AdminCommands.Command} {commands.Name}");
        return found;

        void Add(string name, string longForm, string text, IChatCommand command, bool isForAdmins)
            => found.Add(new("/" + name, isForAdmins || name == longForm ? "" : "/" + longForm, text, PrivilegeOf(command), isForAdmins));

        // The mods describe their parts in the language of the player for the completion in the chat, so the same texts serve here.
        // The completion leaves out what this player cannot do right now. Our mods call those texts "guild-home-description".
        void AddParts(IChatCommand command, string name, string longForm, string[] path)
        {
            var texts = Hints(api, main, player, path);
            foreach (var (word, part) in command.AllSubcommands)
            {
                string partLong = $"{longForm} {word}", partShort = part.RootAliases?.FirstOrDefault(commands.Owns) ?? $"{name} {word}";
                var help = commands.Help.FirstOrDefault(line => line.Long == partLong);
                string key = help != null ? "help-" + help.TextKey : partShort.Replace(' ', '-') + "-description";
                Add(partShort, partLong, commands.Texts.Has(key) ? commands.Texts.In(language, key) : texts.GetValueOrDefault(word) ?? part.Description ?? "", part, isForAdmins: false);
                AddParts(part, partShort, partLong, [.. path, word]);
            }
        }

        // Without the settings. They have pages of their own in the window.
        void AddAdminParts(IChatCommand command, string name)
        {
            var settings = SettingsCommand.Of(command);
            var texts = Hints(api, AdminCommands.Command, player, [commands.Name]);
            foreach (var (word, part) in command.AllSubcommands.Where(part => settings?.Owns(part.Key) != true))
            {
                if (commands.AdminHelp.All(line => line.Area != $"{commands.Name} {word}")) Add($"{name} {word}", "", texts.GetValueOrDefault(word) ?? part.Description ?? "", part, isForAdmins: true);
            }
        }
    }

    private static Dictionary<string, string> Hints(ICoreServerAPI api, string command, IServerPlayer player, string[] path)
    {
        var hints = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!SharedCommands.All(api).TryGetValue(command, out var words)) return hints;
        foreach (var (word, hint) in words(player, path))
        {
            if (hint != "") hints.TryAdd(word, hint);
        }
        return hints;
    }

    private static IChatCommand? PartOf(IChatCommand? command, string[] words)
    {
        foreach (string word in words)
        {
            // The last words can be a value, such as the mod behind "reload". Then the rights of the command count.
            if (command?.AllSubcommands.TryGetValue(word, out var part) == true) command = part;
        }
        return command;
    }

    /// <summary>A part without its own privilege needs the one of the command it belongs to.</summary>
    private static string PrivilegeOf(IChatCommand command) => (command as ChatCommandImpl)?.GetPrivilege() is { Length: > 0 } privilege ? privilege : Privilege.chat;
}
