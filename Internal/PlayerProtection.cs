using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace TrksCore.Internal;

/// <summary>
/// Changes the game with Harmony so some players take no damage and keep their body values. /afk of TRKS Essentials and the test mode use
/// it. The game stays untouched until one of them needs it.
/// </summary>
public sealed class PlayerProtection
{
    private const string HarmonyId = "trkscore.protection", SharedKey = "trkscore-protection";

    // Other mods with their own body values. The behavior of a protected player does not tick, so its values stay as they are.
    // The mods stay optional, that is why they are only known by name. To support another mod, add a line.
    private static readonly (string ModId, string BehaviorType)[] FrozenBehaviors =
    [
        ("hydrateordiedrate", "HydrateOrDiedrate.EntityBehaviorThirst")
    ];

    // Harmony patches are static, so they reach the players through this. Only set while the patches are active.
    private static PlayerProtection? active;

    private readonly Harmony harmony = new(HarmonyId);
    private readonly ICoreServerAPI api;
    private readonly ILogger logger;
    private readonly List<Group> groups = [];
    private readonly List<(string ModName, bool Works)> otherMods = [];

    /// <summary>Players that somebody protects.</summary>
    /// <param name="Contains">Gets a player UID.</param>
    /// <param name="IsAway">True for players who are not really there: creatures ignore them, they do not heal, and others can sleep without them.</param>
    public sealed record Group(Predicate<string> Contains, bool IsAway);

    private PlayerProtection(ICoreServerAPI api)
    {
        this.api = api;
        logger = api.ModLoader.GetMod(TrksCoreModSystem.ModId)?.Logger ?? api.Logger;
    }

    /// <summary>Runs with the player UID when a player takes damage other than hunger.</summary>
    public event Action<string>? Damaged;

    /// <summary>Installed mods whose values are frozen too, or cannot be. Known after the first Add.</summary>
    public IReadOnlyList<(string ModName, bool Works)> OtherMods => otherMods;

    public static PlayerProtection Of(ICoreServerAPI api) => ObjectCacheUtil.GetOrCreate(api, SharedKey, () => new PlayerProtection(api));

    /// <summary>Throws if the game has changed so much that a patch no longer fits. Nothing is protected then.</summary>
    public void Add(Group group)
    {
        if (active != this) Apply();
        groups.Add(group);
    }

    public void Remove(Group group) => groups.Remove(group);

    /// <summary>Called by Core when the server stops.</summary>
    internal static void Stop(ICoreServerAPI api)
    {
        if (ObjectCacheUtil.TryGet<PlayerProtection>(api, SharedKey) is { } protection && active == protection) protection.Undo();
    }

    private void Undo()
    {
        harmony.UnpatchAll(HarmonyId);
        active = null;
    }

    private void Apply()
    {
        active = this;
        try
        {
            // Animals, monsters, players, falling, fire, drowning, cold and hunger
            Patch(typeof(EntityPlayer), nameof(EntityPlayer.ShouldReceiveDamage), nameof(BeforeDamage), nameof(AfterDamage));
            Patch(typeof(EntityBehaviorHunger), "ReduceSaturation", prefix: nameof(BeforeHunger));
            // No free healing while away
            Patch(typeof(EntityBehaviorHealth), "ApplyRegenAndHunger", prefix: nameof(BeforeRegeneration));
            Patch(typeof(EntityBehaviorBodyTemperature), "updateBodyTemperature", nameof(BeforeTemperature), nameof(AfterTemperature));
            Patch(typeof(EntityBehaviorTemporalStabilityAffected), nameof(EntityBehavior.OnGameTick), nameof(BeforeStability), nameof(AfterStability));
            // The game has an old and a new system for creatures
            Patch(typeof(AiTaskBaseTargetable), "targetablePlayerMode", postfix: nameof(AfterTargetCheckOld));
            Patch(typeof(AiTaskBaseTargetableR), "TargetablePlayerMode", postfix: nameof(AfterTargetCheckNew));
            // Players who are away do not have to sleep for other players to skip the night.
            Patch(typeof(ModSleeping), nameof(ModSleeping.AreAllPlayersSleeping), postfix: nameof(AfterSleepCheck));
        }
        catch
        {
            Undo();
            throw;
        }
        FreezeOtherMods();
        logger.VerboseDebug("The protection of players is active.");
    }

    private void FreezeOtherMods()
    {
        otherMods.Clear();
        foreach (var (modId, behaviorType) in FrozenBehaviors)
        {
            if (api.ModLoader.GetMod(modId) is not { } mod) continue;
            try
            {
                var type = AccessTools.TypeByName(behaviorType) ?? throw new TypeLoadException($"{behaviorType} not found");
                Patch(type, nameof(EntityBehavior.OnGameTick), prefix: nameof(BeforeFrozenTick));
                logger.Notification("The protection of players also freezes the values of the mod \"{0}\".", modId);
                otherMods.Add((mod.Info!.Name!, true));
            }
            catch (Exception e)
            {
                // The protection against damage still works.
                logger.Warning("The values of the mod \"{0}\" cannot be frozen for protected players, its version may not be supported: {1}", modId, e.Message);
                otherMods.Add((mod.Info!.Name!, false));
            }
        }
    }

    private void Patch(Type type, string method, string? prefix = null, string? postfix = null)
    {
        const BindingFlags declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var target = type.GetMethod(method, declared) ?? throw new MissingMethodException(type.FullName, method);
        harmony.Patch(target, Own(prefix), Own(postfix));
    }

    private static HarmonyMethod? Own(string? name) => name == null ? null : new HarmonyMethod(typeof(PlayerProtection), name);

    private bool IsAway(string uid) => groups.Exists(group => group.IsAway && group.Contains(uid));

    // In single player the client runs in the same process, but only the server knows who is protected.
    private static string? UidOf(Entity? entity) => entity is EntityPlayer player && player.World.Side == EnumAppSide.Server ? player.PlayerUID : null;

    private static bool IsProtected(Entity? entity) => UidOf(entity) is { } uid && active?.groups.Exists(group => group.Contains(uid)) == true;

    private static bool IsAway(Entity? entity) => UidOf(entity) is { } uid && active?.IsAway(uid) == true;

    // A prefix that returns false skips the original method.

    private static bool BeforeDamage(EntityPlayer __instance, DamageSource? damageSource, ref bool __result)
    {
        if (!IsProtected(__instance) || damageSource?.Type == EnumDamageType.Heal) return true;
        __result = false;
        return false;
    }

    private static void AfterDamage(EntityPlayer __instance, DamageSource? damageSource, float damage, bool __result)
    {
        if (!__result || damage <= 0 || __instance.World.Side != EnumAppSide.Server) return;
        if (damageSource?.Type is EnumDamageType.Heal or EnumDamageType.Hunger) return;
        active?.Damaged?.Invoke(__instance.PlayerUID);
    }

    private static bool BeforeHunger(EntityBehavior __instance, ref bool __result)
    {
        if (!IsProtected(__instance.entity)) return true;
        __result = false;
        return false;
    }

    private static bool BeforeRegeneration(EntityBehavior __instance) => !IsAway(__instance.entity);

    private static bool BeforeFrozenTick(EntityBehavior __instance) => !IsProtected(__instance.entity);

    // The original methods also do other things, so they run and only the value is put back.

    private static void BeforeTemperature(EntityBehaviorBodyTemperature __instance, out float? __state)
        => __state = IsProtected(__instance.entity) ? __instance.CurBodyTemperature : null;

    private static void AfterTemperature(EntityBehaviorBodyTemperature __instance, float? __state)
    {
        if (__state != null) __instance.CurBodyTemperature = __state.Value;
    }

    private static void BeforeStability(EntityBehaviorTemporalStabilityAffected __instance, out double? __state)
        => __state = IsProtected(__instance.entity) ? __instance.OwnStability : null;

    private static void AfterStability(EntityBehaviorTemporalStabilityAffected __instance, double? __state)
    {
        if (__state != null) __instance.OwnStability = __state.Value;
    }

    private static void AfterTargetCheckOld(IPlayer? player, ref bool __result)
    {
        if (IsAway(player?.Entity)) __result = false;
    }

    private static void AfterTargetCheckNew(EntityPlayer target, ref bool __result)
    {
        if (IsAway(target)) __result = false;
    }

    private static void AfterSleepCheck(ref bool __result)
    {
        var protection = active;
        if (protection == null) return;

        bool isSomebodyAway = false;
        int sleepingPlayers = 0;
        int awakePlayers = 0;

        foreach (var player in protection.api.World.AllOnlinePlayers.OfType<IServerPlayer>())
        {
            if (player.ConnectionState != EnumClientState.Playing || player.WorldData.CurrentGameMode == EnumGameMode.Spectator) continue;

            if (protection.IsAway(player.PlayerUID))
            {
                isSomebodyAway = true;
                continue;
            }

            if (player.Entity?.MountedOn is BlockEntityBed) sleepingPlayers++;
            else awakePlayers++;
        }

        if (isSomebodyAway) __result = sleepingPlayers > 0 && awakePlayers == 0;
    }
}
