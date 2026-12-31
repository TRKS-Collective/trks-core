using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using ColorOf = System.Func<Vintagestory.API.Server.IServerPlayer, int, string?>;
using TagOf = System.Func<Vintagestory.API.Server.IServerPlayer, int, TrksCore.Api.ChatTag?>;

namespace TrksCore.Api;

/// <summary>Something in brackets behind the name of a player in the chat, as in "Alva [Wolves]: Hello".</summary>
/// <param name="Text">Without the brackets.</param>
/// <param name="Color">Such as "#ff9d1c". Without one it looks like the rest of the line.</param>
public sealed record ChatTag(string Text, string? Color = null);

/// <summary>
/// The start of every chat line. Each mod only says what it knows about a player, and Core puts the line together, so mods never get into
/// each other's way. It happens on the server, so players see it without any mod.
/// </summary>
public static partial class ChatNames
{
    private const string SharedKey = "trkscore-chat-names";
    private const string Open = "<strong>", Close = "</strong>", CloseColor = "</font>";

    private sealed record Parts(List<ColorOf> Colors, List<TagOf> Tags);

    /// <summary>Gives names a colour. The colours of the game for its team and supporters stay. If two mods have one for a player, the first counts.</summary>
    /// <param name="color">Gets the player and the id of the chat group. Returns a colour such as "#ff9d1c", or null.</param>
    public static void AddNameColor(ICoreServerAPI api, ColorOf color) => PartsOf(api).Colors.Add(color);

    /// <summary>Adds something in brackets behind the names.</summary>
    /// <param name="tag">Gets the player and the id of the chat group. Returns null for nothing.</param>
    public static void AddTag(ICoreServerAPI api, TagOf tag) => PartsOf(api).Tags.Add(tag);

    /// <summary>A line that looks like a real one, for tests under "/op-trks debug".</summary>
    public static string Sample(string playerName, string text, string? color, params ChatTag[] tags)
        => Rewrite($"{Open}{playerName}:{Close} {text}", playerName, color, tags);

    /// <summary>Called once by Core.</summary>
    internal static void Start(ICoreServerAPI api, ILogger logger)
    {
        var (colors, tags) = PartsOf(api);

        T? Ask<T>(System.Func<IServerPlayer, int, T?> part, IServerPlayer player, int group) where T : class
        {
            try
            {
                return part(player, group);
            }
            catch (Exception e)
            {
                // The message itself has to arrive in any case.
                logger.Error("A part of the chat line of {0} failed.", player.PlayerName);
                logger.Error(e);
                return null;
            }
        }

        void OnChat(IServerPlayer player, int group, ref string message, ref string data, BoolRef consumed)
        {
            string? color = colors.Select(part => Ask(part, player, group)).FirstOrDefault(found => found != null);
            message = Rewrite(message, player.PlayerName, color, tags.Select(part => Ask(part, player, group)).OfType<ChatTag>().ToList());
        }

        // After all mods have started, so the ones that write their own chat line come first.
        api.Event.ServerRunPhase(EnumServerRunPhase.GameReady, () => api.Event.PlayerChat += OnChat);
    }

    /// <summary>The game has already written "Name:" in front, with a colour for its team and supporters. A line that looks different comes from another mod and stays as it is.</summary>
    private static string Rewrite(string line, string name, string? color, IReadOnlyCollection<ChatTag> tags)
    {
        string end = $"{name}:{Close}";
        int at = line.IndexOf(end, StringComparison.Ordinal);
        int open = at < 0 ? -1 : line.LastIndexOf(Open, at, StringComparison.Ordinal);
        if (open < 0) return line;

        string before = line[..open], title = line[(open + Open.Length)..at] + name, rest = line[(at + end.Length)..];
        bool hasColor = rest.StartsWith(CloseColor, StringComparison.Ordinal);
        if (hasColor) rest = rest[CloseColor.Length..];

        string colon = tags.Count == 0 ? ":" : "";
        string start = $"{Open}{title}{colon}{Close}";
        var text = new StringBuilder(before).Append(hasColor ? start + CloseColor : Colored(color, start));

        // The game drops a space that stands alone between two tags, so it is inside of one.
        foreach (var tag in tags) text.Append(Colored(tag.Color, $"{Open} [{tag.Text.Replace("<", "&lt;").Replace(">", "&gt;")}]{Close}"));
        if (tags.Count > 0) text.Append($"{Open}:{Close}");
        return text.Append(rest).ToString();
    }

    private static string Colored(string? color, string text) => color != null && IsColor().IsMatch(color) ? $"<font color=\"{color}\">{text}{CloseColor}" : text;

    private static Parts PartsOf(ICoreServerAPI api) => ObjectCacheUtil.GetOrCreate(api, SharedKey, () => new Parts([], []));

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex IsColor();
}
