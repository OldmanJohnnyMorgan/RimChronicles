using HarmonyLib;
using RimChronicles.Game.Crisis.Operations;
using RimChronicles.Game.Engine;
using RimWorld;
using Verse;

namespace RimChronicles.Game.Patches;

// Scouting rework (2026-12-01): what the scouts reported takes the cheese out of kill boxes.
// Every body here is guarded (code review fix 3): a failure is logged once and vanilla carries on.

/// <summary>A power's troops know every trap their scouts reported: vanilla then makes them path around it (cost 800)
/// and never spring it. Runs on pathfinder worker threads too, so it only reads <see cref="TrapKnowledge"/>'s snapshot
/// and the pawn's lord, as vanilla's own check does.</summary>
[HarmonyPatch(typeof(Building_Trap), nameof(Building_Trap.KnowsOfTrap))]
public static class KnownTrapPatch
{
    public static void Postfix(Building_Trap __instance, Pawn p, ref bool __result)
    {
        try
        {
            if (!__result && p?.lord?.LordJob is LordJob_RcOperation job && __instance.Map is { } map
                && TrapKnowledge.Knows(job.power, map.uniqueID, __instance.Position))
            {
                __result = true;
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(KnownTrapPatch), ex);
        }
    }
}

/// <summary>A siege camp's mortars, when the scouts found a kill box, put most of their shells on the known traps and
/// on the wall the assault means to break. Mortars scatter (9 cells), so this saturates the area rather than snipes.</summary>
[HarmonyPatch(typeof(Building_TurretGun), nameof(Building_TurretGun.TryFindNewTarget))]
public static class SiegeMortarTargetPatch
{
    /// <summary>The share of a camp mortar's shots aimed at the kill box.</summary>
    public const float KillBoxShare = 0.6f;

    public static void Postfix(Building_TurretGun __instance, ref LocalTargetInfo __result)
    {
        try
        {
            if (__instance.def.building?.IsMortar != true || __instance.Faction is not { IsPlayer: false } faction
                || __instance.Map is not { } map || !faction.HostileTo(Faction.OfPlayer))
            {
                return;
            }

            var power = KillBoxTargets.PowerOf(faction);
            if (KillBoxTargets.StateOf(power) is not { KillBox: true } || KillBoxTargets.CampSpot(map, power) is null
                || !Rand.Chance(KillBoxShare))
            {
                return;
            }

            var verb = __instance.AttackVerb;
            var targets = new List<Thing>();
            if (KillBoxTargets.BreachWall(map, power) is { } wall)
            {
                targets.Add(wall);
            }

            targets.AddRange(KillBoxTargets.KnownTraps(map, power));
            var inRange = targets.Where(t =>
            {
                var d = t.Position.DistanceTo(__instance.Position);
                return d >= verb.verbProps.EffectiveMinRange(t, __instance) && d <= verb.EffectiveRange;
            }).ToList();

            // The wall half the time when there is one, else a known trap.
            var wallInRange = inRange.FirstOrDefault(t => t is not Building_Trap);
            var trapsInRange = inRange.OfType<Building_Trap>().ToList();
            if (wallInRange is not null && (trapsInRange.Count == 0 || Rand.Chance(0.5f)))
            {
                __result = wallInRange;
            }
            else if (trapsInRange.Count > 0)
            {
                __result = trapsInRange.RandomElement();
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(SiegeMortarTargetPatch), ex);
        }
    }
}
