using RimChronicles.Core.Engine;
using RimChronicles.Core.Snapshots;
using RimWorld;
using Verse;

namespace RimChronicles.Game.Plots;

/// <summary>Blocks story beats while a home map is under attack, or while the colony's mood is in crisis: average mood
/// in the "desperate" band, or half or more of the colonists in a mental break. Major-plot beats join this in Stage 5.
/// <see cref="Crisis"/> is the crises' gate: a crisis operation on the map doesn't count as an attack, so the other
/// power may join it (its own crisis already waits out its own operation).</summary>
public sealed class ColonyPacingGate(bool ignoreCrisisRaids = false) : IPacingGate
{
    public static readonly ColonyPacingGate Instance = new();

    public static readonly ColonyPacingGate Crisis = new(ignoreCrisisRaids: true);

    public string? BlockReason()
    {
        foreach (var map in Find.Maps)
        {
            if (map.IsPlayerHome && UnderAttack(map))
            {
                return "the colony is under attack";
            }
        }

        var colonists = PawnsFinder.AllMaps_FreeColonists;
        if (colonists.Count == 0)
        {
            return "no colonists";
        }

        var moods = colonists.Select(p => p.needs?.mood?.CurLevel).Where(m => m.HasValue).Select(m => m!.Value).ToList();
        if (ColonyMood.FromAverage(moods.Count == 0 ? null : moods.Average()) == ColonyMood.Desperate)
        {
            return "colony mood is in crisis";
        }

        if (colonists.Count(p => p.InMentalState) * 2 >= colonists.Count)
        {
            return "half the colonists are in a mental break";
        }

        return null;
    }

    private bool UnderAttack(Map map)
    {
        if (!ignoreCrisisRaids)
        {
            return GenHostility.AnyHostileActiveThreatToPlayer(map);
        }

        // The powers whose crisis operation is under way: their troops and camps don't count.
        var raiding = RimChroniclesGameComponent.Current is { } c
            ? Core.Powers.Power.All.Where(p => c.CrisisOf(p).Running is not null).Select(Powers.PowerFactions.Of).OfType<Faction>().ToList()
            : [];
        return map.attackTargetsCache.TargetsHostileToColony.Any(t => GenHostility.IsActiveThreatToPlayer(t) && !raiding.Contains(t.Thing.Faction));
    }
}
