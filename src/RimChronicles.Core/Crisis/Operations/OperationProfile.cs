using RimChronicles.Core.Crisis.Siege;

namespace RimChronicles.Core.Crisis.Operations;

/// <summary>What a phase of an operation does. The game turns each into a lord toil.</summary>
public enum PhaseKind
{
    /// <summary>Attack the colony.</summary>
    Assault,

    /// <summary>Attack, but only to learn the defenses; it pulls back early.</summary>
    Probe,

    /// <summary>Go for one pawn (the decapitation target).</summary>
    Hunt,

    /// <summary>Breachers open a way through the walls and the rest follow (vanilla's breaching assault).</summary>
    Breach,

    /// <summary>Fall back to the staging point; reinforcements join at the end if the reserve allows.</summary>
    Regroup,

    /// <summary>Leave the map, carrying downed allies where it's safe.</summary>
    Retreat,

    /// <summary>Walk to a spot (the siege camp) before the next phase.</summary>
    Travel,

    /// <summary>Dig in: build the camp in stages, man its mortars and defend it.</summary>
    Siege,

    /// <summary>Go for one held pawn: free a captive, or bring down a defector.</summary>
    Retrieve,
}

/// <summary>What moves an operation from one phase to the next.</summary>
public enum PhaseTrigger
{
    /// <summary>The share of the force lost (dead, downed or fled) passes <see cref="PhaseLink.Value"/>.</summary>
    LossesOver,

    /// <summary><see cref="PhaseLink.Value"/> ticks in the phase.</summary>
    TimeUp,

    /// <summary>The hunted pawn is down, dead or gone.</summary>
    TargetDown,

    /// <summary>The crisis is over, or the colony made peace: every raid pulls out.</summary>
    Abandoned,

    /// <summary>The force reached the spot it was walking to.</summary>
    Arrived,

    /// <summary>The siege camp lost most of its builders while the force is still strong (<see cref="SiegeRules.AfterBuildersFall"/>).</summary>
    BuildersLost,
}

public sealed record PhaseLink(PhaseTrigger Trigger, string To, float Value = 0)
{
    /// <summary>How this ending counts: reaching the goal, being beaten back, or calling it off.</summary>
    public string Outcome { get; init; } = Trigger switch
    {
        PhaseTrigger.LossesOver => OperationOutcome.Repelled,
        PhaseTrigger.Abandoned => OperationOutcome.Aborted,
        _ => OperationOutcome.Succeeded,
    };
}

public sealed record Phase(string Name, PhaseKind Kind, IReadOnlyList<PhaseLink> Links);

/// <summary>
/// An operation's shape (crisis spec §5.2): its phases and what moves it between them, the share of the budget that
/// arrives at once, and the reserve held back for reinforcements. The game builds the lord's state graph from this, so
/// the retreat rules are checked here, on plain data (fairness rule 6).
/// </summary>
public sealed record OperationProfile(string Operation, string Start, IReadOnlyList<Phase> Phases, float ForceShare = 1, float ReserveShare = 0)
{
    public Phase? Find(string name) => Phases.FirstOrDefault(p => p.Name == name);

    /// <summary>The phases reachable from the start.</summary>
    public IReadOnlyList<Phase> Reachable()
    {
        var seen = new List<Phase>();
        var queue = new Queue<string>([Start]);
        while (queue.Count > 0)
        {
            if (Find(queue.Dequeue()) is not { } phase || seen.Contains(phase))
            {
                continue;
            }

            seen.Add(phase);
            foreach (var link in phase.Links)
            {
                queue.Enqueue(link.To);
            }
        }

        return seen;
    }

    /// <summary>True when every reachable phase can still fall back to a retreat after losses (fairness rule 6: no
    /// raid fights to the last pawn, except the final assault).</summary>
    public bool RetreatsOnLosses() => Reachable().All(p => p.Kind == PhaseKind.Retreat || LossPathToRetreat(p.Name, []));

    private bool LossPathToRetreat(string from, HashSet<string> visited)
    {
        if (!visited.Add(from) || Find(from) is not { } phase)
        {
            return false;
        }

        return phase.Links.Any(l => Find(l.To) is { } next
            && ((l.Trigger == PhaseTrigger.LossesOver && next.Kind == PhaseKind.Retreat) || (l.Trigger == PhaseTrigger.LossesOver && LossPathToRetreat(next.Name, visited))));
    }
}

/// <summary>The crisis operations' shapes. Numbers are first guesses for the balance pass (C14).</summary>
public static class OperationProfiles
{
    public const string Retreat = "retreat";

    /// <summary>A probing raid looks for about six in-game hours, then leaves to report. Six, not two: on a big map the
    /// walk in alone could take two hours, so it turned back before reaching the colony (playtest 2026-11-30).</summary>
    public const int ProbeTicks = 15000;

    public const int HuntTicks = 10000;
    public const int RegroupTicks = 2500;

    private static readonly Phase RetreatPhase = new(Retreat, PhaseKind.Retreat, []);

    public static readonly OperationProfile ProbingRaid = new(CrisisOperations.ProbingRaid, "probe",
    [
        new("probe", PhaseKind.Probe,
        [
            new(PhaseTrigger.LossesOver, Retreat, 0.25f),
            new(PhaseTrigger.TimeUp, Retreat, ProbeTicks),
            new(PhaseTrigger.Abandoned, Retreat),
        ]),
        RetreatPhase,
    ], ForceShare: 0.5f);

    public static readonly OperationProfile Decapitation = new(CrisisOperations.Decapitation, "hunt",
    [
        new("hunt", PhaseKind.Hunt,
        [
            new(PhaseTrigger.TargetDown, Retreat),
            new(PhaseTrigger.LossesOver, Retreat, 0.5f),
            new(PhaseTrigger.TimeUp, Retreat, HuntTicks),
            new(PhaseTrigger.Abandoned, Retreat),
        ]),
        RetreatPhase,
    ], ForceShare: 0.8f);

    /// <summary>The shape most operations share: attack (or breach); regroup once after heavy losses and come back
    /// with the reserve; leave after heavier losses.</summary>
    public static OperationProfile Standard(string operation, PhaseKind first = PhaseKind.Assault) => new(operation, "assault",
    [
        new("assault", first,
        [
            new(PhaseTrigger.LossesOver, "regroup", 0.4f),
            new(PhaseTrigger.Abandoned, Retreat),
        ]),
        new("regroup", PhaseKind.Regroup,
        [
            new(PhaseTrigger.TimeUp, "second", RegroupTicks) { Outcome = OperationOutcome.Running },
            new(PhaseTrigger.LossesOver, Retreat, 0.6f),
            new(PhaseTrigger.Abandoned, Retreat),
        ]),
        new("second", PhaseKind.Assault,
        [
            new(PhaseTrigger.LossesOver, Retreat, 0.6f),
            new(PhaseTrigger.Abandoned, Retreat),
        ]),
        RetreatPhase,
    ], ForceShare: 0.75f, ReserveShare: 0.25f);

    /// <summary>The siege (crisis spec §5.5): walk to the camp spot, dig in and build in stages, then attack, either
    /// when most builders fall while the force is strong, or after <see cref="SiegeRules.SiegeTicks"/>. It leaves after
    /// heavy losses at any point. Its reserve comes in waves through the camp's drop-pod beacon, not after a regroup.</summary>
    public static readonly OperationProfile Siege = new(CrisisOperations.SiegeWithBombardment, "travel",
    [
        new("travel", PhaseKind.Travel,
        [
            new(PhaseTrigger.LossesOver, Retreat, 0.4f),
            new(PhaseTrigger.Arrived, "siege") { Outcome = OperationOutcome.Running },
            new(PhaseTrigger.TimeUp, "siege", SiegeRules.TravelTicks) { Outcome = OperationOutcome.Running },
            new(PhaseTrigger.Abandoned, Retreat),
        ]),
        new("siege", PhaseKind.Siege,
        [
            new(PhaseTrigger.LossesOver, Retreat, SiegeRules.RetreatLosses),
            new(PhaseTrigger.BuildersLost, "assault") { Outcome = OperationOutcome.Running },
            new(PhaseTrigger.TimeUp, "assault", SiegeRules.SiegeTicks) { Outcome = OperationOutcome.Running },
            new(PhaseTrigger.Abandoned, Retreat),
        ]),
        new("assault", PhaseKind.Assault,
        [
            new(PhaseTrigger.LossesOver, Retreat, SiegeRules.AssaultRetreatLosses),
            new(PhaseTrigger.Abandoned, Retreat),
        ]),
        RetreatPhase,
    ], ForceShare: 0.7f, ReserveShare: 0.3f);

    /// <summary>Retrieval (crisis spec §5.2, §5.6): drop in near a captive or defector the colony holds and go for
    /// them. A freed captive, or a defector down or dead, ends it (the retreat carries a downed one off); so do heavy
    /// losses, or running out of time.</summary>
    public static readonly OperationProfile Retrieval = new(CrisisOperations.Retrieval, "retrieve",
    [
        new("retrieve", PhaseKind.Retrieve,
        [
            new(PhaseTrigger.TargetDown, Retreat),
            new(PhaseTrigger.LossesOver, Retreat, 0.5f),
            new(PhaseTrigger.TimeUp, Retreat, HuntTicks) { Outcome = OperationOutcome.Repelled },
            new(PhaseTrigger.Abandoned, Retreat),
        ]),
        RetreatPhase,
    ], ForceShare: 0.8f);

    /// <summary>The finale's assault fights to the end; it only pulls out if the crisis itself ends.</summary>
    public static readonly OperationProfile FinalAssault = new(CrisisOperations.FinalAssault, "assault",
    [
        new("assault", PhaseKind.Assault, [new(PhaseTrigger.Abandoned, Retreat)]),
        RetreatPhase,
    ]);

    public static OperationProfile For(string operation) => operation switch
    {
        // The Hollow Choir's (War in Heaven W7): each takes the shape of the Imperial operation it mirrors.
        CrisisOperations.ProbingSwarm => ProbingRaid with { Operation = operation },
        CrisisOperations.Burrowing => Decapitation with { Operation = operation },
        CrisisOperations.FinalChorus => FinalAssault with { Operation = operation },
        CrisisOperations.ClusterSiege => Siege with { Operation = operation },
        CrisisOperations.ProbingRaid => ProbingRaid,
        CrisisOperations.Decapitation => Decapitation,
        CrisisOperations.FinalAssault => FinalAssault,
        CrisisOperations.Breach => Standard(operation, PhaseKind.Breach),
        CrisisOperations.SiegeWithBombardment => Siege,
        CrisisOperations.Retrieval => Retrieval,
        _ => Standard(operation),
    };
}
