using RimChronicles.Core.Plots.Nemesis;

namespace RimChronicles.Core.Plots.Faces;

/// <summary>Who a face is.</summary>
public enum FaceKind
{
    /// <summary>A running Nemesis plot's nemesis: the raid is the plot's raid beat.</summary>
    Nemesis,

    /// <summary>An escaped raider with a grudge and no plot yet: the raid starts their Nemesis plot.</summary>
    ReturningRaider,
}

/// <summary>A plot character who could ride in a storyteller raid, as plain data the game reads.</summary>
/// <param name="Faction">The pawn's faction, by name: the raid must be theirs.</param>
/// <param name="Order">Priority within its kind, lowest first: the plot's start day, or the grudge's rank by strength.</param>
/// <param name="NotReady">Why it can't join now, or null when it can.</param>
public sealed record FaceCandidate(FaceKind Kind, string PawnId, string Name, string Faction, int Order, string? NotReady, string PlotId = "", string GrudgeKillerId = "")
{
    public bool Ready => NotReady is null;
}

/// <summary>A storyteller raid as the face rules see it, read just before it arrives.</summary>
/// <param name="Ours">Fired by Rim Chronicles itself (a nemesis raid, a ship-launch raid).</param>
/// <param name="Quest">Part of a quest.</param>
/// <param name="Raiders">Pawns in the raid before any face joins.</param>
public sealed record RaidInfo(string Faction, string Strategy, int Raiders, bool HomeMap, bool Hostile, bool Ours = false, bool Quest = false);

/// <summary>
/// Faces in the storyteller's raids (docs/SPEC-storyteller-faces): which raids may carry a plot character, when a
/// plot is ready for it, and the chances. Plain rules over plain data; the game reads the world and applies the pick.
/// </summary>
public static class FaceRules
{
    public const double NemesisChance = 0.5;
    public const double ReturningRaiderChance = 0.35;

    /// <summary>A face never joins a smaller raid, so a nemesis doesn't arrive almost alone.</summary>
    public const int MinRaiders = 3;

    /// <summary>The raid strategies that attack right away (by def name). Sieges, staging, friendly raids and other
    /// mods' strategies are left alone: vanilla's strategy classes share no common base to test instead.</summary>
    public static readonly IReadOnlySet<string> Strategies = new HashSet<string>(StringComparer.Ordinal)
    {
        "ImmediateAttack", "ImmediateAttackSmart", "ImmediateAttackSappers", "ImmediateAttackBreaching", "ImmediateAttackBreachingSmart",
        "EmergeFromWater",
    };

    /// <summary>Why this raid can't carry a face, or null when it can.</summary>
    public static string? RaidProblem(RaidInfo raid) => raid switch
    {
        { Ours: true } => "Rim Chronicles fired it",
        { Quest: true } => "it is part of a quest",
        { HomeMap: false } => "not on a home map",
        { Hostile: false } => "not hostile",
        _ when !Strategies.Contains(raid.Strategy) => $"its strategy ({raid.Strategy}) doesn't attack right away",
        _ when raid.Raiders < MinRaiders => $"only {raid.Raiders} raiders",
        _ => null,
    };

    /// <summary>
    /// Why a Nemesis plot isn't ready for a raid beat, or null when it is: its next step must be the raid or the second
    /// raid and be among its options now (not while a hunt is under way); the template's minimum gap
    /// (<paramref name="minGapDays"/>, already scaled by story intensity) must have passed since its last beat; and in
    /// the Choice beat, the colony must have answered, or the letter timed out.
    /// </summary>
    public static string? NemesisNotReady(Plot plot, int minGapDays, int today)
    {
        if (plot.Ended)
        {
            return "the plot has ended";
        }

        if (plot.Beat == PlotBeat.Hook && plot.BeatDay < 0)
        {
            return "it hasn't been sighted yet";
        }

        var step = NemesisArc.NextStep(plot);
        if (step is not (NemesisStep.Raid or NemesisStep.SecondRaid))
        {
            return $"its next step is {step}";
        }

        if (!NemesisArc.Transitions(plot).Any(t => t.Step == step.ToString()))
        {
            return "a quest or letter is under way";
        }

        if (plot.Beat == PlotBeat.Choice && string.IsNullOrEmpty(plot.Fact(NemesisArc.Choice)) && today < plot.NextBeatDay)
        {
            return "the colony hasn't answered the bounty letter yet";
        }

        var ready = plot.BeatDay + Math.Max(1, minGapDays);
        return today < ready ? $"too soon after its last beat (ready on day {ready})" : null;
    }

    /// <summary>
    /// The face for this raid, or null: one ready candidate of the raid's faction, nemeses before returning raiders and
    /// then by order, if the raid qualifies, no face joined a raid today (<paramref name="lastFaceDay"/>) and the
    /// chance roll (<paramref name="roll"/> in [0, 1)) passes. <paramref name="force"/> (Dev Mode) skips the chance and
    /// the one-a-day rule, not the others.
    /// </summary>
    public static FaceCandidate? Pick(IEnumerable<FaceCandidate> candidates, RaidInfo raid, double roll, int today, int lastFaceDay, bool force = false)
    {
        if (RaidProblem(raid) is not null || (!force && lastFaceDay == today))
        {
            return null;
        }

        var face = candidates.Where(c => c.Ready && c.Faction == raid.Faction)
            .OrderBy(c => c.Kind)
            .ThenBy(c => c.Order)
            .FirstOrDefault();
        if (face is null)
        {
            return null;
        }

        var chance = face.Kind == FaceKind.Nemesis ? NemesisChance : ReturningRaiderChance;
        return force || roll < chance ? face : null;
    }
}
