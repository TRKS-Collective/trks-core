using System;
using System.Collections.Generic;
using System.Linq;
using TrksCore.Api;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Answer = (bool Success, string Text);

namespace TrksCore.Internal;

/// <summary>
/// "/op-trks reload {mod}" reads the settings file of a TRKS mod again while the server runs. It cannot replace the mod itself, because
/// the game loads the code of a mod only once.
/// </summary>
public static class ReloadCommand
{
    public const string Area = "reload";

    // The name before /op-trks. Remove it in the version after the next release.
    private const string OldCommand = "reload";

    // Mods from before Core have their own copy of this class, so the shared list only uses types of .NET.
    private const string SharedKey = "trks-reload";

    /// <summary>Called once by Core.</summary>
    public static void Register(ModCommands commands)
    {
        var mods = Mods(commands.Api);
        IEnumerable<KeyValuePair<string, string>> Words(IServerPlayer player, string[] arguments) => arguments.Length > 0 ? [] : mods.Keys.Select(name => KeyValuePair.Create(name, ""));
        IChatCommand SetUp(IChatCommand command, OnCommandDelegate handler) => command
            .WithDescription(CoreText.In(Lang.CurrentLocale, "reload-description"))
            .RequiresPrivilege(Privilege.controlserver)
            .WithArgs(commands.Api.ChatCommands.Parsers.OptionalWord("mod"))
            .HandleWith(handler);

        commands.AddShortcut(OldCommand, $"{AdminCommands.Command} {Area}",
            () => SetUp(commands.Api.ChatCommands.Create(OldCommand), ModCommands.Renamed(args => Run(commands.Api, mods, args), $"/{AdminCommands.Command} {Area}")), Words, isOptional: true);
        if (commands.AddAdmin(Area, Words) is { } command) SetUp(command, args => Run(commands.Api, mods, args));
    }

    /// <param name="reload">Gets the language of the answer.</param>
    /// <returns>False if a mod of somebody else owns /op-trks.</returns>
    public static bool Add(ICoreServerAPI api, string name, System.Func<string, Answer> reload)
    {
        Mods(api)[name] = reload;
        return AdminCommands.IsAvailable(api);
    }

    private static SortedDictionary<string, System.Func<string, Answer>> Mods(ICoreServerAPI api)
        => ObjectCacheUtil.GetOrCreate(api, SharedKey, () => new SortedDictionary<string, System.Func<string, Answer>>(StringComparer.OrdinalIgnoreCase));

    private static TextCommandResult Run(ICoreServerAPI api, SortedDictionary<string, System.Func<string, Answer>> mods, TextCommandCallingArgs args)
    {
        string language = CoreText.LanguageOf(args.Caller);
        if (!mods.TryGetValue(args[0] as string ?? "", out var reload)) return TextCommandResult.Error(CoreText.In(language, "reload-which", string.Join(", ", mods.Keys)));
        using var by = ChangeMessage.By(api, args.Caller);
        var (success, text) = reload(language);
        return success ? TextCommandResult.Success(text) : TextCommandResult.Error(text);
    }
}
