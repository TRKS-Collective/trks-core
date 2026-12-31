using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace TrksCore.Internal;

/// <summary>Makes a mod show up as a TRKS mod. Only for mods of TRKS-Collective.</summary>
public static class TrksMod
{
    /// <summary>Call it first in StartServerSide, also if the mod then decides to stay off.</summary>
    /// <param name="gitHubLink">Address of the repository.</param>
    /// <param name="modDbLink">Address of the page in the ModDB, or "" if it has none yet.</param>
    /// <param name="notes">Gets a language and returns lines for the start message, with one of the kinds in ConsoleReport. Asked when the server is ready.</param>
    public static void Register(ICoreServerAPI api, Mod mod, string gitHubLink, string modDbLink,
        System.Func<string, IEnumerable<KeyValuePair<string, string>>>? notes = null)
    {
        ModList.Add(api, mod.Info!, gitHubLink, modDbLink);
        if (notes != null) ConsoleReport.AddNotes(api, mod.Info!.ModID!, notes);
    }
}
