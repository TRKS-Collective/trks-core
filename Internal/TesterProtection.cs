using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace TrksCore.Internal;

/// <summary>Keeps admins who switched the test mode on from losing health, hunger and thirst, until it is off or they leave.</summary>
internal sealed class TesterProtection
{
    private readonly HashSet<string> testers = [];
    private readonly PlayerProtection protection;
    private readonly ILogger logger;
    private bool isAdded;

    public TesterProtection(ICoreServerAPI api, ILogger logger)
    {
        this.logger = logger;
        protection = PlayerProtection.Of(api);
        api.Event.PlayerDisconnect += player => testers.Remove(player.PlayerUID);
    }

    public bool Contains(IPlayer? player) => player != null && testers.Contains(player.PlayerUID);

    public void Start(IPlayer? player)
    {
        if (player == null) return; // The server console has no body.
        try
        {
            // Creatures still attack, because that is part of what an admin may want to see.
            if (!isAdded) protection.Add(new(testers.Contains, IsAway: false));
            isAdded = true;
            testers.Add(player.PlayerUID);
        }
        catch (Exception e)
        {
            logger.Error("Admins in the test mode cannot be protected in this version of the game.");
            logger.Error(e);
        }
    }

    public void StopAll() => testers.Clear();
}
