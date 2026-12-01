using System.Reflection;
using HarmonyLib;
using RimChronicles.Game.Engine;
using RimChronicles.Game.Plots;
using RimWorld;
using Verse;

namespace RimChronicles.Game.Patches;

// Faces in the storyteller's raids (docs/SPEC-storyteller-faces). Every body is guarded: a failure never reaches
// vanilla's raid code, and the scope always closes.

/// <summary>Opens a scope around one raid's execution, and once it has run, the plot takes it as its beat.
/// <c>TryExecuteWorker</c> is protected, so it is named by string.</summary>
[HarmonyPatch(typeof(IncidentWorker_RaidEnemy), "TryExecuteWorker")]
public static class StorytellerRaidScopePatch
{
    public static void Prefix(IncidentParms parms)
    {
        try
        {
            StorytellerFaces.Open(parms);
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(StorytellerRaidScopePatch), ex);
        }
    }

    public static Exception? Finalizer(IncidentParms parms, bool __result, Exception? __exception)
    {
        try
        {
            StorytellerFaces.Close(parms, __exception is null && __result);
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(StorytellerRaidScopePatch), ex);
        }

        return __exception;
    }
}

/// <summary>Just before a raid arrives, a face may join it. <c>Arrive</c> is abstract on the base class, so every concrete
/// override is patched (13 in vanilla 1.7, plus any a mod adds).</summary>
[HarmonyPatch]
public static class StorytellerRaidArrivePatch
{
    public static IEnumerable<MethodBase> TargetMethods() =>
        typeof(PawnsArrivalModeWorker).AllSubclassesNonAbstract()
            .Select(t => AccessTools.DeclaredMethod(t, nameof(PawnsArrivalModeWorker.Arrive), [typeof(List<Pawn>), typeof(IncidentParms)]))
            .Where(m => m is not null && !m.IsAbstract)
            .Cast<MethodBase>()
            .Distinct();

    public static void Prefix(List<Pawn> pawns, IncidentParms parms)
    {
        try
        {
            StorytellerFaces.BeforeArrive(pawns, parms);
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(StorytellerRaidArrivePatch), ex);
        }
    }
}

/// <summary>The raid letter names the face. <c>GetLetterText</c> is protected, so it is named by string.</summary>
[HarmonyPatch(typeof(IncidentWorker_RaidEnemy), "GetLetterText")]
public static class StorytellerRaidLetterPatch
{
    public static void Postfix(IncidentParms parms, ref string __result)
    {
        try
        {
            if (StorytellerFaces.LetterLine(parms) is { } line)
            {
                __result += "\n\n" + line;
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(StorytellerRaidLetterPatch), ex);
        }
    }
}
