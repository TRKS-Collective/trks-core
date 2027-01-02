using System.Collections.Generic;
using TrksCore.Api;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.API.Util;

namespace TrksCore.Internal;

/// <summary>The settings of all mods that use Core. The TRKS window shows them, so mods need to do nothing for it.</summary>
public static class SettingsList
{
    private const string SharedKey = "trkscore-settings";

    /// <param name="Texts">Has a text for each setting, see Setting.TextKey.</param>
    public sealed record Entry(ISettingsFile File, ModTexts Texts);

    /// <summary>By mod id.</summary>
    public static IReadOnlyDictionary<string, Entry> All(ICoreServerAPI api) => Mine(api);

    /// <summary>Changes one setting for an admin, no matter if by command or in the window. Whoever calls it has to check the privilege.</summary>
    /// <param name="word">What the admin typed.</param>
    /// <returns>The answer for the admin.</returns>
    internal static (bool Success, string Text) Change(ICoreServerAPI api, ILogger logger, ISettingsFile file, Setting setting, string word, string language, Caller caller)
    {
        if (!SettingValue.TryRead(api, setting, word, out object? value))
        {
            return (false, $"{CoreText.In(language, "setting-wrong", setting.Path)}\n{SettingValue.Allowed(api, language, setting)}");
        }

        using var by = ChangeMessage.By(api, caller);
        var (success, text) = file.Change(language, setting, value);
        if (success) logger.Audit("{0} set {1} to {2}.", caller.GetName(), setting.Path, SettingValue.Show(value));
        return (success, text);
    }

    internal static void Add(ICoreServerAPI api, string modId, ISettingsFile file, ModTexts texts) => Mine(api)[modId] = new(file, texts);

    private static SortedDictionary<string, Entry> Mine(ICoreServerAPI api) => ObjectCacheUtil.GetOrCreate(api, SharedKey, () => new SortedDictionary<string, Entry>());
}
