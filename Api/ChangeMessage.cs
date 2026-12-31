using System;
using System.Collections.Generic;
using System.Linq;
using TrksCore.Internal;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Vintagestory.API.Util;

namespace TrksCore.Api;

/// <summary>
/// Tells the players in the chat what an admin has changed. Several changes in a row become one message. Settings that change with
/// "/op-trks" are told by themselves after ModCommands.UseSettings, so this is for everything else.
/// Who sees it is the setting ChangeMessage of Core.
/// </summary>
public static class ChangeMessage
{
    private const string SharedKey = "trkscore-changes";
    private const int QuietMs = 3000, LongestMs = 15000, MaxLines = 6;

    // Colours of the TRKS logo.
    private const string Orange = "ff9d1c", Violet = "8b3ff0", Cyan = "22c8ff";

    /// <summary>What one admin changed in one mod. The texts are by what was changed, so only the last value of each counts.</summary>
    private sealed class Pending
    {
        public required string ModName { get; init; }
        public required string? Admin { get; init; }
        public required long SinceMs { get; init; }
        public long LastMs { get; set; }
        public List<(string Key, System.Func<string, string> Text)> Changes { get; } = [];
    }

    private sealed class State
    {
        public List<Pending> Pending { get; } = [];

        /// <summary>Whose command is running, see By.</summary>
        public Caller? Caller { get; set; }
    }

    /// <summary>Adds a change to the next message.</summary>
    /// <param name="mod">The Info of your mod.</param>
    /// <param name="key">What was changed. A later change with the same key replaces this one.</param>
    /// <param name="text">Gets a language and returns the new state, as in "Radius: 12".</param>
    /// <param name="admin">Who did it. Can be missing in a handler of SettingsFile, there Core knows who typed the command.</param>
    public static void Add(ICoreServerAPI api, ModInfo mod, string key, System.Func<string, string> text, IPlayer? admin = null)
    {
        var state = StateOf(api);
        long now = api.World.ElapsedMilliseconds;
        string? name = (admin ?? state.Caller?.Player)?.PlayerName;
        var pending = state.Pending.Find(entry => entry.ModName == mod.Name && entry.Admin == name);
        if (pending == null) state.Pending.Add(pending = new Pending { ModName = mod.Name!, Admin = name, SinceMs = now });
        pending.LastMs = now;
        pending.Changes.RemoveAll(change => change.Key == key);
        pending.Changes.Add((key, text));
    }

    /// <summary>Called once by Core.</summary>
    internal static void Start(ICoreServerAPI api, CoreConfig config)
    {
        var state = StateOf(api);
        api.Event.RegisterGameTickListener(_ =>
        {
            if (state.Pending.Count == 0) return;
            long now = api.World.ElapsedMilliseconds;
            foreach (var pending in state.Pending.Where(entry => now - entry.LastMs >= QuietMs || now - entry.SinceMs >= LongestMs).ToList())
            {
                state.Pending.Remove(pending);
                Send(Receivers(api, config), pending);
            }
        }, 500);
        DebugCommand.Add(api, CoreText.Texts, "changes", "debug-changes", (player, language) =>
        {
            var receivers = DebugCommand.Receivers(api, player);
            if (receivers.Count == 0) return (false, CoreText.In(language, "debug-nobody"));
            var sample = new Pending { ModName = "TRKS Core", Admin = "Alva", SinceMs = 0 };
            sample.Changes.Add(("", reader => Describe(CoreText.Texts, reader, "UpdatePopup", "all")));
            sample.Changes.Add(("", reader => Describe(CoreText.Texts, reader, "JoinMessage", "false")));
            Send(receivers, sample, DebugCommand.Mark);
            return (true, CoreText.In(language, "debug-changes-done"));
        });
    }

    /// <summary>While the result is not disposed, all changes count as done by this caller.</summary>
    internal static IDisposable By(ICoreServerAPI api, Caller caller)
    {
        var state = StateOf(api);
        state.Caller = caller;
        return new Scope(state);
    }

    /// <summary>One setting with its new value and what it means.</summary>
    internal static string Describe(ModTexts texts, string language, string path, string value)
        => $"{path} = {value}{(texts.Has("setting-" + path) ? $" ({texts.In(language, "setting-" + path)})" : "")}";

    private sealed class Scope(State state) : IDisposable
    {
        public void Dispose() => state.Caller = null;
    }

    private static IEnumerable<IServerPlayer> Receivers(ICoreServerAPI api, CoreConfig config)
    {
        string who = (config.ChangeMessage ?? "").Trim().ToLowerInvariant();
        if (who == "off") return [];
        return api.World.AllOnlinePlayers.OfType<IServerPlayer>()
            .Where(player => player.ConnectionState == EnumClientState.Playing && (who != "admins" || player.HasPrivilege(Privilege.controlserver)));
    }

    private static void Send(IEnumerable<IServerPlayer> receivers, Pending pending, string mark = "")
    {
        foreach (var player in receivers) player.SendMessage(GlobalConstants.GeneralChatGroup, mark + Text(pending, player.LanguageCode), EnumChatType.Notification);
    }

    private static string Text(Pending pending, string language)
    {
        string who = pending.Admin == null ? CoreText.In(language, "changes-server") : CoreText.In(language, "changes-by", pending.Admin);
        string title = Colored(Orange, $"<strong>{pending.ModName}</strong>") + Colored(Cyan, $" {who}");
        if (pending.Changes.Count == 1) return $"{title} {pending.Changes[0].Text(language)}";

        var lines = pending.Changes.Take(MaxLines).Select(change => $"\r\n{Colored(Violet, "<strong>»</strong>")} {change.Text(language)}");
        int more = pending.Changes.Count - MaxLines;
        return title + string.Concat(lines) + (more > 0 ? "\r\n" + CoreText.In(language, "changes-more", more) : "");
    }

    private static string Colored(string color, string text) => $"<font color=\"#{color}\">{text}</font>";

    private static State StateOf(ICoreServerAPI api) => ObjectCacheUtil.GetOrCreate(api, SharedKey, () => new State());
}
