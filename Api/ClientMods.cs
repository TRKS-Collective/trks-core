using System.Collections.Generic;
using System.Linq;
using TrksCore.Internal;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.API.Util;

namespace TrksCore.Api;

/// <summary>
/// Knows which online players have a mod in their own game too, so commands can offer the others something that works without it.
/// It only knows Core and mods that name Core as a dependency. A mod has to do nothing for it.
/// </summary>
public static class ClientMods
{
    private const string ChannelName = "trkscore", SharedKey = "trkscore-clients";

    // More than anybody has. Clients can send what they want.
    private const int MaxMods = 200;

    /// <summary>True as soon as the player has finished loading. A client without Core never answers.</summary>
    public static bool Has(ICoreServerAPI api, IPlayer player, string modId)
        => Players(api).TryGetValue(player.PlayerUID, out var mods) && mods.Contains(modId);

    internal static void Start(ICoreServerAPI api)
    {
        var players = Players(api);
        var channel = api.Network.RegisterChannel(ChannelName)
            .RegisterMessageType<ClientHello>()
            .RegisterMessageType<ServerCommands>();
        channel.SetMessageHandler<ClientHello>((player, message) =>
        {
            players[player.PlayerUID] = (message.Mods ?? []).Take(MaxMods).ToHashSet();
            channel.SendPacket(new ServerCommands { Names = [.. SharedCommands.All(api).Keys] }, player);
        });
        api.Event.PlayerDisconnect += player => players.Remove(player.PlayerUID);
    }

    internal static void Start(ICoreClientAPI api, DotCommands dotCommands)
    {
        var channel = api.Network.RegisterChannel(ChannelName)
            .RegisterMessageType<ClientHello>()
            .RegisterMessageType<ServerCommands>()
            .SetMessageHandler<ServerCommands>(message => dotCommands.SetNames(message.Names));
        api.Event.LevelFinalize += () =>
        {
            if (channel.Connected) channel.SendPacket(new ClientHello { Mods = [.. api.ModLoader.Mods.Where(UsesCore).Select(mod => mod.Info!.ModID!)] });
        };
    }

    private static bool UsesCore(Mod mod)
        => mod.Info!.ModID == TrksCoreModSystem.ModId || mod.Info!.Dependencies?.Any(dependency => dependency.ModID == TrksCoreModSystem.ModId) == true;

    private static Dictionary<string, HashSet<string>> Players(ICoreServerAPI api)
        => ObjectCacheUtil.GetOrCreate(api, SharedKey, () => new Dictionary<string, HashSet<string>>());
}
