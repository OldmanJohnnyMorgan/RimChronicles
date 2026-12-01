using HarmonyLib;
using RimChronicles.Core.Video;
using RimChronicles.Game.Engine;
using RimChronicles.Game.Video;
using RimWorld;
using RimWorld.Utility;
using Verse;

namespace RimChronicles.Game.Patches;

// Video plan V2: how each book of the story ends, and the colonists' losses on the way. Each only reads game state and
// records it; every body is guarded (code review fix 3).

/// <summary>A free colonist died: who or what killed them.</summary>
[HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
public static class VideoKillPatch
{
    public static void Prefix(Pawn __instance, out bool __state)
    {
        __state = false;
        try
        {
            __state = __instance.IsFreeColonist;
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoKillPatch), ex);
        }
    }

    public static void Postfix(Pawn __instance, DamageInfo? dinfo, Hediff? exactCulprit, bool __state)
    {
        try
        {
            if (__state && __instance.Dead && Current.ProgramState == ProgramState.Playing && RimChroniclesGameComponent.Current is { } component)
            {
                EndingRecorder.Killed(component, __instance, dinfo, exactCulprit);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoKillPatch), ex);
        }
    }
}

/// <summary>A colonist carried off. 1.7 keeps the pawn's faction; the tracker belongs to the kidnappers' faction.</summary>
[HarmonyPatch(typeof(KidnappedPawnsTracker), nameof(KidnappedPawnsTracker.Kidnap))]
public static class VideoKidnapPatch
{
    public static void Postfix(KidnappedPawnsTracker __instance, Pawn pawn, Pawn kidnapper, Faction ___faction)
    {
        try
        {
            if (pawn.Faction == Faction.OfPlayer && pawn.IsColonist && __instance.KidnappedPawnsListForReading.Contains(pawn)
                && RimChroniclesGameComponent.Current is { } component)
            {
                EndingRecorder.Kidnapped(component, pawn, kidnapper, ___faction);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoKidnapPatch), ex);
        }
    }
}

/// <summary>A free colonist left the colony alive: walked off, or joined another faction (the Choir: converted).</summary>
[HarmonyPatch(typeof(Pawn), nameof(Pawn.SetFaction))]
public static class VideoLeftPatch
{
    public static void Prefix(Pawn __instance, out bool __state)
    {
        __state = false;
        try
        {
            __state = __instance.IsFreeColonist && !__instance.Dead;
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoLeftPatch), ex);
        }
    }

    public static void Postfix(Pawn __instance, Faction newFaction, bool __state)
    {
        try
        {
            if (__state && newFaction != Faction.OfPlayer && !__instance.Dead && Current.ProgramState == ProgramState.Playing
                && RimChroniclesGameComponent.Current is { } component)
            {
                EndingRecorder.Left(component, __instance, newFaction);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoLeftPatch), ex);
        }
    }
}

/// <summary>The game over: no free colonist left. Vanilla sends "everyone is dead" when the countdown reaches 0; the
/// fall is recorded then, once (the count goes on below 0). If a colonist turns up before that, there's no fall.</summary>
[HarmonyPatch(typeof(GameEnder), nameof(GameEnder.GameEndTick))]
public static class VideoGameOverPatch
{
    public static void Postfix(GameEnder __instance, int ___ticksToGameOver)
    {
        try
        {
            if (__instance.gameEnding && ___ticksToGameOver == 0 && RimChroniclesGameComponent.Current is { } component)
            {
                EndingRecorder.Fall(component);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoGameOverPatch), ex);
        }
    }
}

/// <summary>After a fall, a free colonist again (vanilla's new wanderers, or anyone joining): the next book.</summary>
[HarmonyPatch(typeof(GameEnder), nameof(GameEnder.CheckOrUpdateGameOver))]
public static class VideoNewWanderersPatch
{
    public static void Postfix(GameEnder __instance)
    {
        try
        {
            if (!__instance.gameEnding && RimChroniclesGameComponent.Current is { Endings.Fell: true } component
                && PawnsFinder.AllMaps_FreeColonists.Count > 0)
            {
                EndingRecorder.NewWanderers(component);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoNewWanderersPatch), ex);
        }
    }
}

/// <summary>The end-game quests (the Royal Ascent, the ship escape) start the ship countdown with their own text: note
/// which one, so the countdown's end knows.</summary>
[HarmonyPatch(typeof(QuestPart_EndGame), nameof(QuestPart_EndGame.Notify_QuestSignalReceived))]
public static class VideoEndGameQuestPatch
{
    /// <summary>The end-game quest whose countdown is running, until it ends or is replaced.</summary>
    public static VanillaEnding? Pending;

    public static void Prefix(QuestPart_EndGame __instance, Signal signal)
    {
        try
        {
            if (signal.tag == __instance.inSignal && !ShipCountdown.CountingDown)
            {
                Pending = __instance.quest?.root?.defName == "EndGame_RoyalAscent" ? VanillaEnding.RoyalAscent : VanillaEnding.ShipLaunch;
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoEndGameQuestPatch), ex);
        }
    }
}

/// <summary>The ship (or the Royal Ascent's shuttle) left: its credits are next.</summary>
[HarmonyPatch(typeof(ShipCountdown), "CountdownEnded")]
public static class VideoShipLaunchPatch
{
    public static void Prefix()
    {
        try
        {
            var ending = VideoEndGameQuestPatch.Pending ?? VanillaEnding.ShipLaunch;
            VideoEndGameQuestPatch.Pending = null;
            if (RimChroniclesGameComponent.Current is { } component)
            {
                EndingRecorder.Vanilla(component, ending);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoShipLaunchPatch), ex);
        }
    }
}

/// <summary>The Archonexus invoked (Ideology).</summary>
[HarmonyPatch(typeof(ArchonexusCountdown), "EndGame")]
public static class VideoArchonexusPatch
{
    public static void Prefix()
    {
        try
        {
            if (RimChroniclesGameComponent.Current is { } component)
            {
                EndingRecorder.Vanilla(component, VanillaEnding.Archonexus);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoArchonexusPatch), ex);
        }
    }
}

/// <summary>The void embraced (Anomaly).</summary>
[HarmonyPatch(typeof(VoidAwakeningUtility), nameof(VoidAwakeningUtility.EmbraceTheVoid))]
public static class VideoVoidEmbracedPatch
{
    public static void Prefix(Pawn pawn)
    {
        try
        {
            if (RimChroniclesGameComponent.Current is { } component)
            {
                EndingRecorder.Vanilla(component, VanillaEnding.VoidEmbraced, pawn);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoVoidEmbracedPatch), ex);
        }
    }
}

/// <summary>The void's link disrupted (Anomaly).</summary>
[HarmonyPatch(typeof(VoidAwakeningUtility), nameof(VoidAwakeningUtility.DisruptTheLink))]
public static class VideoVoidDisruptedPatch
{
    public static void Prefix(Pawn pawn)
    {
        try
        {
            if (RimChroniclesGameComponent.Current is { } component)
            {
                EndingRecorder.Vanilla(component, VanillaEnding.VoidDisrupted, pawn);
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoVoidDisruptedPatch), ex);
        }
    }
}

/// <summary>The Cerebrex core scavenged or destroyed (Odyssey). Play goes on after its credits.</summary>
[HarmonyPatch(typeof(CompCerebrexCore), "DeactivateCore")]
public static class VideoCerebrexPatch
{
    public static void Prefix(bool scavenging, Pawn? ___interactedPawn)
    {
        try
        {
            if (RimChroniclesGameComponent.Current is { } component)
            {
                EndingRecorder.Vanilla(component, VanillaEnding.Cerebrex, ___interactedPawn, scavenging ? "scavenged" : "destroyed");
            }
        }
        catch (Exception ex)
        {
            Guard.Report(nameof(VideoCerebrexPatch), ex);
        }
    }
}
