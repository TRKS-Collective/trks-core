using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace TrksCore.Api;

/// <summary>The texts of a mod from assets/{domain}/lang, in the language of each player.</summary>
public sealed class ModTexts
{
    /// <param name="domain">Usually the mod id.</param>
    public ModTexts(string domain)
    {
        Domain = domain;
    }

    public string Domain { get; }

    /// <summary>For commands that also work in the server console, where no player is. That one has the language of the server.</summary>
    public static string LanguageOf(Caller caller) => (caller.Player as IServerPlayer)?.LanguageCode ?? Lang.CurrentLocale;

    public string In(string language, string key, params object[] args) => Lang.GetL(language, $"{Domain}:{key}", args);

    public string For(IServerPlayer player, string key, params object[] args) => In(player.LanguageCode, key, args);

    /// <summary>In the language of the server, or of the own game on the client.</summary>
    public string Local(string key, params object[] args) => In(Lang.CurrentLocale, key, args);

    /// <summary>Writes the text into the chat of the player.</summary>
    public void Tell(IServerPlayer player, string key, params object[] args)
        => player.SendMessage(GlobalConstants.GeneralChatGroup, For(player, key, args), EnumChatType.Notification);

    /// <summary>False if the text does not exist, not even in English.</summary>
    public bool Has(string key) => Lang.HasTranslation($"{Domain}:{key}", findWildcarded: false, logErrors: false);
}
