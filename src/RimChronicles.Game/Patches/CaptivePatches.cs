using HarmonyLib;
using RimChronicles.Game.Crisis;
using RimChronicles.Game.Crisis.Captives;
using RimChronicles.Game.Engine;
using RimWorld;
using Verse;

namespace RimChronicles.Game.Patches;

// Crisis C10: the colony's captives, the Empire's and (since the playtest of 2026-12-05) the Choir's. Each patch only records and reacts; none changes what vanilla does.
// Every body is guarded (code review fix 3): a failure here is logged once and never reaches vanilla's caller.

/// <summary>An Imperial taken prisoner is recorded, and the player hears how to question them.</summary>
[HarmonyPatch(typeof(Pawn_GuestTracker), nameof(Pawn_GuestTracker.CapturedBy))]
public static class CaptiveCapturedPatch
{
    public static void Postfix(Pawn ___pawn, Faction by)
    {
        try
        {
            if (by == Faction.OfPlayer && CaptiveOps.Available && ___pawn is { } pawn)
            {
                CaptiveOps.Captured(pawn);
                Crisis.Finale.Stellarch.Fell(pawn, Core.Crisis.StellarchFate.Captured); // only acts on the High Stellarch (C13)
            }

            if (by == Faction.OfPlayer && ___pawn is { } taken && Crisis.Choir.FirstVoice.Is(taken))
            {
                Crisis.Choir.FirstVoice.Fell(taken, Core.Crisis.StellarchFate.Captured); // the First Voice (War in Heaven W9)
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(CaptiveCapturedPatch), ex);
        }
    }
}

/// <summary>A captive recruited after interrogation becomes a defector.</summary>
[HarmonyPatch(typeof(RecruitUtility), nameof(RecruitUtility.Recruit))]
public static class CaptiveRecruitedPatch
{
    public static void Postfix(Pawn pawn, Faction faction)
    {
        try
        {
            if (faction == Faction.OfPlayer && CaptiveOps.Available)
            {
                CaptiveOps.Recruited(pawn);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(CaptiveRecruitedPatch), ex);
        }
    }
}

/// <summary>Releasing an Imperial captive buys a little goodwill and a lighter next operation.</summary>
[HarmonyPatch(typeof(GenGuest), nameof(GenGuest.PrisonerRelease))]
public static class CaptiveReleasedPatch
{
    public static void Prefix(Pawn p, out bool __state)
    {
        __state = false;
        try
        {
            __state = p.IsPrisonerOfColony;
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(CaptiveReleasedPatch), ex);
        }
    }

    public static void Postfix(Pawn p, bool __state)
    {
        try
        {
            if (__state && CaptiveOps.Available)
            {
                CaptiveOps.Released(p);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(CaptiveReleasedPatch), ex);
        }
    }
}

[HarmonyPatch(typeof(ExecutionUtility), nameof(ExecutionUtility.DoExecutionByCut))]
public static class CaptiveExecutedPatch
{
    public static void Postfix(Pawn victim)
    {
        try
        {
            if (CaptiveOps.Available)
            {
                CaptiveOps.Executed(victim);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(CaptiveExecutedPatch), ex);
        }
    }
}

[HarmonyPatch(typeof(GenGuest), nameof(GenGuest.EnslavePrisoner))]
public static class CaptiveEnslavedPatch
{
    public static void Postfix(Pawn prisoner)
    {
        try
        {
            if (CaptiveOps.Available)
            {
                CaptiveOps.Enslaved(prisoner);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(CaptiveEnslavedPatch), ex);
        }
    }
}

/// <summary>Harvesting an organ from an Imperial captive (a violation vanilla already counts as one).</summary>
[HarmonyPatch(typeof(Recipe_RemoveBodyPart), nameof(Recipe_RemoveBodyPart.ApplyOnPawn))]
public static class CaptiveHarvestedPatch
{
    public static void Prefix(Recipe_RemoveBodyPart __instance, Pawn pawn, BodyPartRecord part, out bool __state)
    {
        __state = false;
        try
        {
            __state = pawn.IsPrisonerOfColony && __instance.IsViolationOnPawn(pawn, part, Faction.OfPlayer);
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(CaptiveHarvestedPatch), ex);
        }
    }

    public static void Postfix(Pawn pawn, bool __state)
    {
        try
        {
            if (__state && CaptiveOps.Available)
            {
                CaptiveOps.Harvested(pawn);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(CaptiveHarvestedPatch), ex);
        }
    }
}
