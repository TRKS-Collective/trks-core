using System;
using System.Collections.Generic;

namespace TrksCore.Internal;

/// <summary>Against spam: after a few pings in a row a player has to wait. Pings with a longer break between them do not count as in a row.</summary>
public sealed class PingLimit
{
    private readonly Dictionary<string, (int Count, long LastMs)> players = new();

    /// <summary>Counts one ping, unless the player has to wait.</summary>
    /// <param name="pauseSeconds">How long the wait is. 0 switches it off.</param>
    /// <returns>The seconds to wait, or 0 if the ping is fine.</returns>
    public int Use(string playerUid, long nowMs, int maxInARow, int pauseSeconds)
    {
        var (count, last) = players.GetValueOrDefault(playerUid);
        long left = last + pauseSeconds * 1000L - nowMs;
        if (count == 0 || left <= 0) count = 0;
        else if (count >= Math.Max(1, maxInARow)) return (int)((left + 999) / 1000);
        players[playerUid] = (count + 1, nowMs);
        return 0;
    }
}
