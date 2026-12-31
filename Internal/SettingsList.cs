using System.Collections.Generic;
using TrksCore.Api;
using Vintagestory.API.Server;
using Vintagestory.API.Util;

namespace TrksCore.Internal;

/// <summary>The settings of all mods that use Core. The settings window of a later version shows them, so mods need no update for it.</summary>
public static class SettingsList
{
    private const string SharedKey = "trkscore-settings";

    /// <param name="Texts">Has a text for each setting, see Setting.TextKey.</param>
    public sealed record Entry(ISettingsFile File, ModTexts Texts);

    /// <summary>By mod id.</summary>
    public static IReadOnlyDictionary<string, Entry> All(ICoreServerAPI api) => Mine(api);

    internal static void Add(ICoreServerAPI api, string modId, ISettingsFile file, ModTexts texts) => Mine(api)[modId] = new(file, texts);

    private static SortedDictionary<string, Entry> Mine(ICoreServerAPI api) => ObjectCacheUtil.GetOrCreate(api, SharedKey, () => new SortedDictionary<string, Entry>());
}
