using TrksCore.Api;

namespace TrksCore;

/// <summary>The settings that count for all TRKS mods together. Until Core every mod had its own copy of them.</summary>
public class CoreConfig
{
    /// <summary>Shows the list of TRKS mods with their versions and links in chat when an admin joins.</summary>
    [SettingGroup("messages")]
    public bool JoinMessage { get; set; } = true;

    /// <summary>Looks for newer versions and other TRKS mods on GitHub and in the ModDB. Can be switched with /op-trks updates.</summary>
    [SettingGroup("updates")]
    public bool UpdateCheck { get; set; } = true;

    /// <summary>Shows the TRKS logo and the state of all TRKS mods in the console of a dedicated server.</summary>
    [NeedsRestart]
    [SettingGroup("console")]
    public bool ConsoleReport { get; set; } = true;

    /// <summary>The logo in it: "auto" takes simple characters if the console cannot show the real logo, "full" and "plain" force one of them, "off" leaves it out.</summary>
    [NeedsRestart, SettingChoices("auto", "full", "plain", "off")]
    [SettingGroup("console")]
    public string ConsoleLogo { get; set; } = "auto";

    /// <summary>Who sees a popup in the game when there is a new version: "admins", "all" or "off".</summary>
    [SettingChoices("admins", "all", "off")]
    [SettingGroup("updates")]
    public string UpdatePopup { get; set; } = "admins";

    /// <summary>Who sees a chat message when an admin changes something in a TRKS mod: "all", "admins" or "off".</summary>
    [SettingChoices("all", "admins", "off")]
    [SettingGroup("messages")]
    public string ChangeMessage { get; set; } = "all";
}
