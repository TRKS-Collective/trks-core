using System.Collections.Generic;
using System.Linq;
using System.Text;
using ProtoBuf;
using TrksCore.Api;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Vintagestory.API.Util;

namespace TrksCore.Internal;

/// <summary>A new version of an installed TRKS mod. Unknown links are "".</summary>
[ProtoContract]
public class AvailableUpdate
{
    [ProtoMember(1)] public string ModId { get; set; } = "";
    [ProtoMember(2)] public string Name { get; set; } = "";
    [ProtoMember(3)] public string Installed { get; set; } = "";
    [ProtoMember(4)] public string Newest { get; set; } = "";
    [ProtoMember(5)] public string GitHubDownload { get; set; } = "";
    [ProtoMember(6)] public string ModDbLink { get; set; } = "";
}

/// <summary>
/// All TRKS mods with version and links, installed or not. Admins see them as a coloured chat message when they join, and get a line when an
/// update appears while they play. If there is one, the links lead directly to the download of the new version.
/// Mods from before Core write into the same list and leave the message to the first one, which is Core.
/// </summary>
public class ModList
{
    // Every TRKS mod has to use the same key and the same order of the values. Unknown values are "".
    private const string SharedListKey = "trks-mod-list";
    private const int ModId = 0, Name = 1, InstalledVersion = 2, NewestVersion = 3, GitHubLink = 4, ModDbLink = 5, GitHubDownload = 6, ModDbDownload = 7;

    // Colours of the TRKS logo.
    private const string Orange = "ff9d1c", Violet = "8b3ff0", Cyan = "22c8ff";

    private readonly ICoreServerAPI api;
    private readonly List<string[]> mods;
    private readonly System.Func<bool> isMessageOn;

    /// <param name="isMessageOn">Asked each time, so the setting works without a restart.</param>
    public ModList(ICoreServerAPI api, System.Func<bool> isMessageOn)
    {
        this.api = api;
        this.isMessageOn = isMessageOn;
        mods = SharedList(api);
        api.Event.PlayerNowPlaying += player =>
        {
            if (isMessageOn()) SendToAdmin(player, DescribeAll(mods, player.LanguageCode));
        };
        DebugCommand.Add(api, CoreText.Texts, "chat", "debug-chat", ShowSample);
    }

    /// <param name="gitHubLink">Address of the repository.</param>
    /// <param name="modDbLink">Address of the page in the ModDB, or "" if it has none yet.</param>
    public static void Add(ICoreServerAPI api, ModInfo mod, string gitHubLink, string modDbLink)
        => SharedList(api).Add([mod.ModID!, mod.Name!, mod.Version!, "", gitHubLink, modDbLink, "", ""]);

    /// <summary>Updates that the shared check has found until now, whichever TRKS mod runs it.</summary>
    public static List<AvailableUpdate> FindUpdates(ICoreServerAPI api) => SharedList(api).Where(mod => IsInstalled(mod) && HasUpdate(mod)).Select(ToUpdate).ToList();

    /// <summary>The newest version of every TRKS mod that the check has found, whether it is installed or not, and whether it is an update or not.</summary>
    public static List<AvailableUpdate> FindPublished(ICoreServerAPI api) => SharedList(api).Where(mod => mod[NewestVersion] != "").Select(ToUpdate).ToList();

    /// <summary>The TRKS mods on this server.</summary>
    public static List<(string Id, string Name, string Version)> FindInstalled(ICoreServerAPI api)
        => SharedList(api).Where(IsInstalled).Select(mod => (mod[ModId], mod[Name], mod[InstalledVersion])).ToList();

    private static AvailableUpdate ToUpdate(string[] mod) => new()
    {
        ModId = mod[ModId],
        Name = mod[Name],
        Installed = mod[InstalledVersion],
        Newest = mod[NewestVersion],
        GitHubDownload = mod[GitHubDownload],
        ModDbLink = mod[ModDbDownload] != "" ? mod[ModDbDownload] : mod[ModDbLink]
    };

    /// <summary>False until the first result of the check, or if it found none of the installed mods.</summary>
    public static bool HasNewestVersions(ICoreServerAPI api) => SharedList(api).Exists(mod => IsInstalled(mod) && mod[NewestVersion] != "");

    /// <summary>Takes the result of the update check. Call it on the main thread.</summary>
    public void SetPublishedMods(IEnumerable<PublishedMod> publishedMods)
    {
        foreach (var published in publishedMods)
        {
            string[]? mod = mods.Find(entry => entry[ModId] == published.ModId);
            if (mod == null)
            {
                if (IsPartOfAnother(published.ModId)) continue;
                mod = new[] { published.ModId, published.Name, "", "", "", "", "", "" };
                mods.Add(mod);
            }

            bool isNews = mod[NewestVersion] != published.Version;
            mod[NewestVersion] = published.Version;
            mod[GitHubLink] = published.GitHubLink;
            if (mod[ModDbLink] == "") mod[ModDbLink] = published.ModDbLink;
            mod[GitHubDownload] = published.GitHubDownload;
            mod[ModDbDownload] = published.ModDbDownload;

            if (!isNews || !isMessageOn() || !IsInstalled(mod) || !HasUpdate(mod)) continue;
            foreach (var player in api.World.AllOnlinePlayers.OfType<IServerPlayer>()) SendToAdmin(player, Describe(mod, player.LanguageCode));
        }
    }

    /// <summary>Back to the installed mods only, for when the update check is turned off.</summary>
    public void ForgetPublishedMods()
    {
        mods.RemoveAll(mod => !IsInstalled(mod));
        foreach (var mod in mods) mod[NewestVersion] = "";
    }

    private static List<string[]> SharedList(ICoreServerAPI api) => ObjectCacheUtil.GetOrCreate(api, SharedListKey, () => new List<string[]>());

    private (bool Success, string Text) ShowSample(IServerPlayer? asking, string language)
    {
        var receivers = DebugCommand.Receivers(api, asking);
        if (receivers.Count == 0) return (false, CoreText.In(language, "debug-nobody"));

        // Copies, so the invented versions stay out of the shared list.
        var samples = mods.Where(IsInstalled).Select(mod => (string[])mod.Clone()).ToList();
        foreach (var update in UpdateNews.Samples(api))
        {
            if (samples.Find(mod => mod[ModId] == update.ModId) is not { } mod) continue;
            mod[NewestVersion] = update.Newest;
            mod[GitHubDownload] = mod[GitHubLink];
            mod[ModDbDownload] = "";
        }
        foreach (var player in receivers) SendToAdmin(player, DebugCommand.Mark + DescribeAll(samples, player.LanguageCode));
        return (true, CoreText.In(language, "debug-chat-done", string.Join(", ", receivers.Select(player => player.PlayerName))));
    }

    private static string DescribeAll(List<string[]> mods, string language)
    {
        var text = new StringBuilder($"{Colored(Orange, "<strong>TRKS Mods:</strong>")}{Colored(Cyan, " " + Text(language, "active"))}");
        foreach (var mod in mods.Where(IsInstalled)) text.Append("\r\n").Append(Describe(mod, language));

        var others = mods.Where(mod => !IsInstalled(mod)).ToList();
        if (others.Count > 0) text.Append("\r\n").Append(Colored(Orange, Text(language, "not-installed")));
        foreach (var mod in others) text.Append("\r\n").Append(Describe(mod, language));
        return text.ToString();
    }

    private static string Describe(string[] mod, string language)
    {
        string version = IsInstalled(mod) ? mod[InstalledVersion] : mod[NewestVersion];
        var text = new StringBuilder($"{Colored(Violet, "<strong>»</strong>")} {mod[Name]}{Colored(Cyan, " v" + version)}");

        if (IsInstalled(mod) && HasUpdate(mod))
        {
            // Until the ModDB has the new version too, its link leads to the page of the mod.
            text.Append(Colored(Orange, " " + Text(language, "update", mod[NewestVersion])))
                .Append(Links(mod[GitHubDownload], mod[ModDbDownload] != "" ? mod[ModDbDownload] : mod[ModDbLink]));
        }
        else
        {
            if (IsInstalled(mod) && mod[NewestVersion] != "") text.Append(' ').Append(Text(language, "up-to-date"));
            text.Append(Links(mod[GitHubLink], mod[ModDbLink]));
        }
        return text.ToString();
    }

    // The game drops a space that stands alone between two tags, so spaces are always inside of one.
    private static string Links(string gitHub, string modDb)
        => (gitHub == "" ? "" : Link(gitHub, "GitHub")) + (modDb == "" ? "" : Link(modDb, "ModDB"));

    // TRKS Stacks moved into Essentials 0.8.0, so nobody who has that needs to hear about it.
    private bool IsPartOfAnother(string modId)
        => modId == "trksstacks" && mods.Find(mod => mod[ModId] == "trksessentials") is { } essentials && IsInstalled(essentials)
            && !GameVersion.IsNewerVersionThan("0.8.0", essentials[InstalledVersion]);

    private static bool IsInstalled(string[] mod) => mod[InstalledVersion] != "";

    private static bool HasUpdate(string[] mod) => mod[NewestVersion] != "" && GameVersion.IsNewerVersionThan(mod[NewestVersion], mod[InstalledVersion]);

    private static string Text(string language, string key, params object[] args) => Lang.GetL(language, "trks:" + key, args);

    private static string Colored(string color, string text) => $"<font color=\"#{color}\">{text}</font>";

    private static string Link(string address, string text) => $"{Colored(Violet, " (")}<a href=\"{address}\">{text}</a>{Colored(Violet, ")")}";

    private static void SendToAdmin(IServerPlayer player, string text)
    {
        if (player.HasPrivilege(Privilege.controlserver)) player.SendMessage(GlobalConstants.GeneralChatGroup, text, EnumChatType.Notification);
    }
}
