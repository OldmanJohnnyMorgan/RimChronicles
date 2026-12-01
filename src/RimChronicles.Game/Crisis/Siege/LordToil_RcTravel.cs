using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace RimChronicles.Game.Crisis.Siege;

/// <summary>
/// A siege's walk to its camp spot (the Imperial siege and the Choir's cluster siege). Vanilla's travel toil gives
/// <c>TravelOrLeave</c>, which walks a pawn off the map when it can't reach the spot within its danger limit; a whole
/// cluster siege once left that way, and the jobs carried on into the siege phase. This gives
/// <see cref="TravelDefs.RimChronicles_Travel"/>, which never leaves, and keeps vanilla's arrival check (the
/// <c>TravelArrived</c> memo). Anyone already walking off is stopped.
/// </summary>
public sealed class LordToil_RcTravel(IntVec3 dest) : LordToil_Travel(dest)
{
    private const int CheckEvery = 205;
    private bool _reported;

    public override void UpdateAllDuties()
    {
        foreach (var pawn in lord.ownedPawns)
        {
            if (pawn.mindState is not null)
            {
                pawn.mindState.duty = new PawnDuty(TravelDefs.RimChronicles_Travel, Data.dest);
            }
        }
    }

    public override void LordToilTick()
    {
        base.LordToilTick();
        if (Find.TickManager.TicksGame % CheckEvery != 0)
        {
            return;
        }

        foreach (var pawn in lord.ownedPawns)
        {
            if (pawn.Spawned && pawn.CurJob is { exitMapOnArrival: true })
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
        }

        ReportUnreachable();
    }

    /// <summary>Dev Mode: says once which pawns couldn't reach the spot within vanilla's travel danger limit, so a
    /// playtest log shows why a siege would have walked off before this toil.</summary>
    private void ReportUnreachable()
    {
        if (_reported || !Prefs.DevMode)
        {
            return;
        }

        var stuck = lord.ownedPawns.Where(p => p.Spawned && !p.Downed && !p.CanReach(Data.dest, PathEndMode.OnCell, Danger.Some)).ToList();
        if (stuck.Count == 0)
        {
            return;
        }

        _reported = true;
        var deadly = stuck.Count(p => p.CanReach(Data.dest, PathEndMode.OnCell, Danger.Deadly));
        Log.Message($"[Rim Chronicles] Siege travel: {stuck.Count} of {lord.ownedPawns.Count} can't reach the camp spot {Data.dest} within "
            + $"Danger.Some ({deadly} can within Danger.Deadly), e.g. {stuck[0].LabelShort} at {stuck[0].Position}, "
            + $"{stuck[0].Position.GetRoom(stuck[0].Map)?.Temperature:0}C there.");
    }
}

[DefOf]
public static class TravelDefs
{
    public static DutyDef RimChronicles_Travel = null!;

    static TravelDefs() => DefOfHelper.EnsureInitializedInCtor(typeof(TravelDefs));
}
