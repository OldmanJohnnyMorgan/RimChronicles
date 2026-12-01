using RimChronicles.Core.Crisis;
using RimChronicles.Core.Powers;
using RimChronicles.Game.Crisis.Choir;
using RimChronicles.Game.Crisis.Siege;
using RimChronicles.Game.Powers;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace RimChronicles.Game.Crisis.Operations;

/// <summary>
/// What a power's troops know of the colony's traps (scouting rework, 2026-12-01), as a snapshot the trap check can read
/// from any thread: vanilla asks <c>Building_Trap.KnowsOfTrap</c> while costing paths, and 1.7 does that in pathfinder
/// jobs off the main thread. The main thread builds a new snapshot and swaps it in; nothing ever changes one in place.
/// </summary>
public static class TrapKnowledge
{
    private sealed record Snapshot(int MapId, HashSet<int> Cells);

    private static volatile Snapshot? _empire;
    private static volatile Snapshot? _choir;

    /// <summary>Rebuilds both powers' snapshots for <paramref name="map"/> from their reports. Main thread only.</summary>
    public static void Refresh(Map map)
    {
        if (RimChroniclesGameComponent.Current is not { } component)
        {
            _empire = _choir = null;
            return;
        }

        _empire = Build(map, component.Crisis);
        _choir = Build(map, component.ChoirCrisis);
    }

    /// <summary>Forgets everything (a new game or a load).</summary>
    public static void Clear() => _empire = _choir = null;

    /// <summary>Whether <paramref name="power"/>'s troops know of a trap at <paramref name="cell"/> on the map with id
    /// <paramref name="mapId"/>. Safe off the main thread.</summary>
    public static bool Knows(string power, int mapId, IntVec3 cell)
    {
        var snapshot = power == Power.Choir.Id ? _choir : _empire;
        return snapshot is not null && snapshot.MapId == mapId && snapshot.Cells.Contains(Key(cell.x, cell.z));
    }

    private static Snapshot? Build(Map map, CrisisState state) =>
        state.Traps.Count == 0 ? null : new Snapshot(map.uniqueID, [.. state.Traps.Select(t => Key(t.X, t.Z))]);

    private static int Key(int x, int z) => (x << 16) | (z & 0xFFFF);
}

/// <summary>Where a siege means to break in when its scouts found a kill box, and the known traps still standing.</summary>
public static class KillBoxTargets
{
    /// <summary>The power whose troops <paramref name="faction"/> are: the Choir's, else the Empire's.</summary>
    public static Power PowerOf(Faction? faction) =>
        faction is not null && faction == PowerFactions.Of(Power.Choir) ? Power.Choir : Power.Empire;

    /// <summary>The power's crisis report, or null.</summary>
    public static CrisisState? StateOf(Power power) => RimChroniclesGameComponent.Current?.CrisisOf(power);

    /// <summary>The camp of <paramref name="power"/>'s siege (or cluster siege) on the map, if one is there.</summary>
    public static IntVec3? CampSpot(Map map, Power power) =>
        power == Power.Choir ? ClusterCamp.On(map)?.spot : SiegeCamp.On(map)?.spot;

    /// <summary>The wall to break: the first colony wall (or other building that blocks the way) on the straight line
    /// from <paramref name="power"/>'s siege camp to the colony's centre. Null without a kill box on the report, a camp,
    /// or a wall in the way.</summary>
    public static Building? BreachWall(Map map, Power power)
    {
        if (StateOf(power) is not { KillBox: true } || CampSpot(map, power) is not { } camp
            || SiegeSpotSampler.ColonyCentre(map) is not { } centre)
        {
            return null;
        }

        foreach (var cell in GenSight.BresenhamCellsBetween(camp, centre).ToList())
        {
            if (cell.InBounds(map) && cell.GetEdifice(map) is { } b && b.Faction == Faction.OfPlayer
                && (b.def.IsWall || b.def.passability == Traversability.Impassable))
            {
                return b;
            }
        }

        return null;
    }

    /// <summary>The traps on <paramref name="power"/>'s report that still stand on the map.</summary>
    public static List<Building_Trap> KnownTraps(Map map, Power power) =>
        StateOf(power) is not { } state
            ? []
            : state.Traps.Select(t => new IntVec3(t.X, 0, t.Z)).Where(c => c.InBounds(map))
                .Select(c => c.GetFirstThing<Building_Trap>(map)).OfType<Building_Trap>()
                .Where(t => t.Faction == Faction.OfPlayer).ToList();
}

/// <summary>
/// The Imperial assault when the scouts found a kill box: vanilla's breaching assault, but aimed at the colony's centre
/// along the straight line from where the troops stand, so it cuts through the walls instead of walking the corridor.
/// </summary>
public sealed class LordToil_RcBreach : LordToil_AssaultColonyBreaching
{
    // As vanilla's curves for the breach's width and margin (private there).
    private static readonly SimpleCurve BreachRadius = new() { new CurvePoint(0f, 1f), new CurvePoint(120f, 2f) };
    private static readonly SimpleCurve WalkMargin = new() { new CurvePoint(0f, 2f), new CurvePoint(60f, 4f) };

    public LordToil_RcBreach()
    {
        useAvoidGrid = true;
    }

    public override void UpdateAllDuties()
    {
        if (lord.ownedPawns.Any() && !Data.breachDest.IsValid && SiegeSpotSampler.ColonyCentre(Map) is { } centre)
        {
            Data.Reset();
            Data.preferMelee = Rand.Chance(0.5f);
            Data.breachStart = lord.ownedPawns[0].PositionHeld;
            Data.breachDest = centre;
            var count = lord.ownedPawns.Count;
            Data.breachingGrid.CreateBreachPath(Data.breachStart, Data.breachDest, (int)Math.Round(BreachRadius.Evaluate(count)),
                (int)Math.Round(WalkMargin.Evaluate(count)), useAvoidGrid);
        }

        base.UpdateAllDuties(); // with the destination set, vanilla keeps it
    }
}
