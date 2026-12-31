using System;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;

namespace TrksCore.Internal;

/// <summary>
/// Until Core every TRKS mod had its own copy of the shared settings. The first start takes them over. It has to run before the other mods
/// start, because they write their files again without these settings.
/// </summary>
internal static class OldSettings
{
    private static readonly string[] Files = ["trksstacks.json", "trksessentials.json", "trksguilds.json"];

    /// <summary>What an admin switched off in one mod stays off for all.</summary>
    public static CoreConfig Read(ICoreServerAPI api, ILogger logger)
    {
        var config = new CoreConfig();
        foreach (string file in Files)
        {
            try
            {
                if (api.LoadModConfig(file) is not { Exists: true } old) continue;
                config.JoinMessage &= old[nameof(CoreConfig.JoinMessage)].AsBool(true);
                config.UpdateCheck &= old[nameof(CoreConfig.UpdateCheck)].AsBool(true);
                config.ConsoleReport &= old[nameof(CoreConfig.ConsoleReport)].AsBool(true);
                if (config.ConsoleLogo == "auto") config.ConsoleLogo = TextOf(old, nameof(CoreConfig.ConsoleLogo), config.ConsoleLogo);

                string popup = TextOf(old, nameof(CoreConfig.UpdatePopup), config.UpdatePopup);
                if (popup == "off" || popup == "all" && config.UpdatePopup != "off") config.UpdatePopup = popup;
                logger.Notification("Took over the shared settings from {0}.", file);
            }
            catch (Exception e)
            {
                logger.Warning("Could not take over the shared settings from {0}: {1}", file, e.Message);
            }
        }
        return config;
    }

    private static string TextOf(JsonObject settings, string name, string fallback)
        => settings[name].AsString(fallback)?.Trim().ToLowerInvariant() is { Length: > 0 } text ? text : fallback;
}
