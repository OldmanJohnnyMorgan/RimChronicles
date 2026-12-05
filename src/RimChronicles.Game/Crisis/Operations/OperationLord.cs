using RimChronicles.Core.Crisis;
using RimChronicles.Core.Powers;
using RimChronicles.Core.Crisis.Battle;
using RimChronicles.Core.Crisis.Operations;
using RimChronicles.Core.Crisis.Pieces;
using RimChronicles.Core.Crisis.Siege;
using RimChronicles.Core.Crisis.Units;
using RimChronicles.Game.Crisis.Captives;
using RimChronicles.Game.Crisis.Psykers;
using RimChronicles.Game.Crisis.Siege;
using RimChronicles.Game.Crisis.Units;
using RimChronicles.Game.Empire;
using RimChronicles.Game.Engine;
using LudeonTK;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace RimChronicles.Game.Crisis.Operations;

/// <summary>
/// A crisis operation's lord (crisis C6): its state graph is built from Core's <see cref="OperationProfile"/>, so the
/// phases and the retreat rules tested there are the ones that run. It keeps the squad's focus target, sends in the
/// reserve after a regroup, has a probe's scouts note the doors they see and report those that got away with, and
/// records how the operation ended.
/// </summary>
public sealed class LordJob_RcOperation : LordJob, ILordAvoidTraps
{
    private const int FocusTicks = 250;

    /// <summary>A soldier this close to a held captive frees them (Retrieval).</summary>
    public const float FreeReach = 1.9f;

    public string operation = "";
    public CrisisStage stage;
    public float reserve;
    public IntVec3 staging;
    public Pawn? target;

    /// <summary>Fired from Dev Mode: it doesn't pull out when there's no crisis.</summary>
    public bool dev;

    /// <summary>The siege camp, for a siege (C8); null for other operations.</summary>
    public SiegeCamp? siege;

    /// <summary>The Choir's cluster siege camp (War in Heaven W8); null for other operations.</summary>
    public Choir.ClusterCamp? cluster;

    /// <summary>Whose operation (War in Heaven W7): the Empire's (<c>empire</c>, the default, so older saves load as
    /// before) or the Hollow Choir's (<c>choir</c>).</summary>
    public string power = Power.Empire.Id;

    /// <summary>The Choir's chain of command: <c>commanded[i]</c> is a mech that <c>commandedBy[i]</c> commands. When a
    /// commander is killed or downed, its mechs shut down (tech spec R4).</summary>
    public List<Pawn?> commanded = [];

    public List<Pawn?> commandedBy = [];

    /// <summary>A probe made since the scouting rework (2026-12-01): its scouts note the doors they see, and only what
    /// the ones who got away saw is reported. False for older saves' operations, which report nothing.</summary>
    public bool scouting;

    /// <summary>The probe's sightings and who got away.</summary>
    public ScoutLog scouts = new();

    /// <summary>A scout sees a door this close, with a clear line to it.</summary>
    public const float ScoutSight = 20f;

    private const int ScoutTicks = 250;

    /// <summary>Whether the assault breaches the walls (an Imperial operation, other than the psychic assault, whose
    /// scouts found a kill box): 1 yes,
    /// 0 no, -1 not decided yet (decided once, when the graph is first built). Older saves load as 0.</summary>
    public int breachWalls = -1;

    private bool _scoutingDone;
    private bool _ended;
    private bool _reserveSent;
    private int _focusTick = -1;
    private Pawn? _focus;

    public LordJob_RcOperation()
    {
    }

    public LordJob_RcOperation(string operation, CrisisStage stage, float reserve, IntVec3 staging, Pawn? target, bool dev)
    {
        this.operation = operation;
        this.stage = stage;
        this.reserve = reserve;
        this.staging = staging;
        this.target = target;
        this.dev = dev;
        scouting = OperationProfiles.For(operation) is { } profile && profile.Find(profile.Start)?.Kind == PhaseKind.Probe;
    }

    public override bool GuiltyOnDowned => true;

    /// <summary>As vanilla's smart raids: the troops know about 3 traps in 10 by chance, as well as every trap their
    /// scouts reported (<see cref="TrapKnowledge"/>).</summary>
    public float AvoidTrapRatio => 0.3f;

    public bool IsChoir => power == Power.Choir.Id;

    /// <summary>The crisis this operation belongs to.</summary>
    private static CrisisState? StateFor(string power) =>
        RimChroniclesGameComponent.Current is { } c ? (power == Power.Choir.Id ? c.ChoirCrisis : c.Crisis) : null;

    /// <summary>Records that <paramref name="commander"/> commands <paramref name="mech"/>.</summary>
    public void Command(Pawn mech, Pawn commander)
    {
        commanded.Add(mech);
        commandedBy.Add(commander);
    }

    /// <summary>The mechs <paramref name="commander"/> commands.</summary>
    public IEnumerable<Pawn> MechsOf(Pawn commander)
    {
        for (var i = 0; i < commanded.Count; i++)
        {
            if (commandedBy[i] == commander && commanded[i] is { } mech)
            {
                yield return mech;
            }
        }
    }

    /// <summary>A Choir commander was killed or downed: each mech it commanded that's still in the fight shuts down
    /// where it stands (<c>CompMechanoid.Deactivate</c>: it never goes feral, and any colonist can dismantle it, W6).</summary>
    public override void Notify_PawnLost(Pawn p, PawnLostCondition condition)
    {
        base.Notify_PawnLost(p, condition);
        if (scouting && condition == PawnLostCondition.ExitedMap)
        {
            scouts.GotAway(p.thingIDNumber);
            if (p.carryTracker?.CarriedThing is Pawn { Dead: false } carried)
            {
                scouts.GotAway(carried.thingIDNumber); // a downed scout carried off by a comrade gets away too
            }
        }

        if (!IsChoir || condition is not (PawnLostCondition.Killed or PawnLostCondition.Incapped or PawnLostCondition.MadePrisoner))
        {
            return;
        }

        var map = Map;
        var silent = MechsOf(p).Where(m => !m.Dead && m.Spawned && lord.ownedPawns.Contains(m)).ToList();
        for (var i = commanded.Count - 1; i >= 0; i--)
        {
            if (commandedBy[i] == p)
            {
                commanded.RemoveAt(i);
                commandedBy.RemoveAt(i);
            }
        }

        foreach (var mech in silent)
        {
            mech.TryGetComp<CompMechanoid>()?.Deactivate(); // vanilla's ToSleep tells the lord the mech is lost (Incapped)
        }

        if (silent.Count > 0 && map is not null)
        {
            Messages.Message($"With {p.LabelShort} down, {silent.Count} of the Choir's mechs fall silent. Any colonist can dismantle them.",
                new LookTargets(silent), MessageTypeDefOf.PositiveEvent);
        }
    }

    /// <summary>No vanilla panic flee: the profile's loss links are the only retreat, so it isn't cut short at a random
    /// 40–70% of losses and always ends in <see cref="LordToil_RcRetreat"/>, which carries off the downed.</summary>
    public override bool AddFleeToil => false;

    public OperationProfile Profile => OperationProfiles.For(operation);

    public override StateGraph CreateGraph()
    {
        var graph = new StateGraph();
        var profile = Profile;
        if (breachWalls < 0)
        {
            // The psychic assault keeps its walk behind the Praetorians (it still knows the scouted traps): breaching
            // would make every Reclamation attack a breach raid.
            breachWalls = !IsChoir && operation != CrisisOperations.PsychicAssault && profile.Phases.Any(p => p.Kind == PhaseKind.Assault)
                && StateFor(power) is { KillBox: true } ? 1 : 0;
        }

        var toils = new Dictionary<string, LordToil>();
        foreach (var phase in profile.Phases)
        {
            LordToil toil = phase.Kind switch
            {
                PhaseKind.Regroup => new LordToil_DefendPoint(staging, 8f, 6f),
                PhaseKind.Retreat => new LordToil_RcRetreat(),
                PhaseKind.Breach => new LordToil_AssaultColonyBreaching(),
                PhaseKind.Travel => new LordToil_RcTravel(siege?.spot ?? cluster?.spot ?? staging),
                PhaseKind.Siege => cluster is not null ? new Choir.LordToil_RcClusterSiege() : new LordToil_RcSiege(),
                PhaseKind.Retrieve => new LordToil_RcRetrieve(),
                PhaseKind.Probe => new LordToil_RcProbe(),
                PhaseKind.Assault when breachWalls == 1 => new LordToil_RcBreach(),
                _ => new LordToil_RcAssault(),
            };
            toils[phase.Name] = toil;
            graph.AddToil(toil);
        }

        graph.StartingToil = toils[profile.Start];
        foreach (var phase in profile.Phases)
        {
            foreach (var link in phase.Links)
            {
                if (!toils.TryGetValue(link.To, out var to))
                {
                    continue;
                }

                var transition = new Transition(toils[phase.Name], to);
                transition.AddTrigger(TriggerFor(link));
                transition.AddPreAction(new TransitionAction_Custom(() => OnLink(phase, link)));
                if (Profile.Find(link.To)?.Kind != PhaseKind.Retreat)
                {
                    transition.AddPostAction(new TransitionAction_Custom(StopLeaving));
                }

                graph.AddTransition(transition);
            }
        }

        return graph;
    }

    private Trigger TriggerFor(PhaseLink link) => link.Trigger switch
    {
        PhaseTrigger.LossesOver => new Trigger_FractionPawnsLost(link.Value),
        PhaseTrigger.TimeUp => new Trigger_TicksPassed((int)link.Value),
        PhaseTrigger.TargetDown => new Trigger_TickCondition(TargetDone, 60),
        PhaseTrigger.Arrived => new Trigger_Memo("TravelArrived"),
        PhaseTrigger.BuildersLost => new Trigger_TickCondition(() => (siege is not null && siege.AfterBuilders(lord) == AfterBuilders.Assault)
            || (cluster is not null && cluster.AfterMechanitors(lord) == AfterBuilders.Assault), 250),
        _ => new Trigger_TickCondition(() => !dev && Abandoned(), 250),
    };

    /// <summary>
    /// The target is dealt with: dead, gone, or freed. A captive the colony still holds on this map isn't, even downed
    /// by pain shock or carried by a warden (playtest 2026-12-05). A prisoner keeps their own faction while held, so
    /// "freed" is no longer a prisoner and back in the power's faction: checking the faction alone ended every retrieval
    /// the moment it began, and the squad left without breaking in. For a hunt or a defector, down is done.
    /// </summary>
    private bool TargetDone()
    {
        if (target is null || target.Dead)
        {
            return true;
        }

        if (target.IsPrisonerOfColony)
        {
            return target.MapHeld != Map;
        }

        if (lord.faction is { } own && target.Faction == own)
        {
            return true; // freed
        }

        return target.Downed || !target.Spawned || target.Map != Map;
    }

    /// <summary>A new phase that isn't the retreat: anyone still walking off the map (a job left over from before)
    /// stops and takes up the new phase's duty.</summary>
    private void StopLeaving()
    {
        foreach (var pawn in lord.ownedPawns.ToList())
        {
            if (pawn.Spawned && pawn.CurJob is { exitMapOnArrival: true } && pawn.CurJobDef != JobDefOf.Kidnap
                && pawn.CurJobDef != JobDefOf.CarryDownedPawnToExit)
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
        }
    }

    /// <summary>The crisis is off or over, or the colony made peace with the power.</summary>
    private bool Abandoned() => IsChoir ? Choir.ChoirCrisisDriver.Abandoned() : EmpireAbandoned();

    private static bool EmpireAbandoned() =>
        !CrisisDriver.Available || EmpireDriver.EmpireFaction is not { } empire || !empire.HostileTo(Faction.OfPlayer)
        || RimChroniclesGameComponent.Current is not { } c || CrisisDriver.Stage(c, empire).Stage == CrisisStage.None;

    private void OnLink(Phase from, PhaseLink link)
    {
        if (from.Kind == PhaseKind.Probe && scouting)
        {
            Look(); // a last look before pulling back
        }

        var to = Profile.Find(link.To)?.Kind;
        if (from.Kind == PhaseKind.Regroup && link.Outcome == OperationOutcome.Running)
        {
            SendReserve(); // the regroup is over: back in, with the reserve
        }
        else if (to == PhaseKind.Retreat)
        {
            End(link.Outcome);
        }

        if (from.Kind == PhaseKind.Siege && to == PhaseKind.Assault && Map is not null && cluster is not null)
        {
            Messages.Message(link.Trigger == PhaseTrigger.BuildersLost
                    ? "The Choir's cluster has lost most of its mechanitors, but it still has the strength to attack: it's coming in."
                    : "The Choir's cluster has grown all it will: it's coming in.",
                new TargetInfo(cluster.spot, Map), MessageTypeDefOf.ThreatBig);
        }

        if (from.Kind == PhaseKind.Siege && to == PhaseKind.Assault && Map is not null && siege is not null)
        {
            Messages.Message(link.Trigger == PhaseTrigger.BuildersLost
                    ? "The Imperial siege has lost most of its builders, but it still has the strength to attack: it's coming in."
                    : "The Imperial siege is done digging in: it's coming in.",
                new TargetInfo(siege.spot, Map), MessageTypeDefOf.ThreatBig);
        }
    }

    /// <summary>The camp's relay and beacon work while the siege lasts, including its assault, but not in the retreat.</summary>
    public override void LordJobTick()
    {
        base.LordJobTick();
        if (Find.TickManager.TicksGame % ScoutTicks == 0 && Map is { } here)
        {
            TrapKnowledge.Refresh(here); // the troops know what their scouts reported
            if (scouting && lord.CurLordToil is LordToil_RcProbe or LordToil_RcAssault)
            {
                Look();
            }
        }

        if (operation == CrisisOperations.Retrieval && Find.TickManager.TicksGame % 60 == 0)
        {
            TryFree();
        }

        if (siege is not null && Find.TickManager.TicksGame % 250 == 0 && lord.CurLordToil is not LordToil_RcRetreat)
        {
            siege.JobTick(lord, this);
        }

        if (cluster is not null && Find.TickManager.TicksGame % 250 == 0 && lord.CurLordToil is not LordToil_RcRetreat)
        {
            cluster.JobTick(lord, this, growing: lord.CurLordToil is Choir.LordToil_RcClusterSiege);
        }
    }

    private void End(string outcome)
    {
        if (_ended || outcome == OperationOutcome.Running)
        {
            return;
        }

        _ended = true;
        if (siege is not null && lord?.Map is not null)
        {
            siege.Teardown(lord);
        }

        if (cluster is not null && lord?.Map is not null)
        {
            cluster.Teardown(lord);
        }

        if (StateFor(power) is { Running: { } running } state && running.Operation == operation)
        {
            state.Ended(outcome);
        }

        if (Prefs.DevMode)
        {
            Log.Message($"[Rim Chronicles] Crisis {operation}: {outcome}.");
        }
    }

    /// <summary>Retrieval: a standing soldier beside the held captive frees them; they join the squad and leave with it.</summary>
    private void TryFree()
    {
        if (target is not { IsPrisonerOfColony: true, Dead: false, Spawned: true } captive || lord.faction is not { } faction
            || !lord.ownedPawns.Any(p => p.Spawned && !p.Downed && p.Map == captive.Map && p.Position.DistanceTo(captive.Position) <= FreeReach))
        {
            return;
        }

        captive.guest.SetGuestStatus(null);
        if (captive.Faction != faction)
        {
            captive.SetFaction(faction);
        }

        lord.AddPawn(captive);
        if (Prefs.DevMode)
        {
            Log.Message($"[Rim Chronicles] Retrieval freed {captive.LabelShort}{(captive.Downed ? " (downed: to be carried off)" : "")}.");
        }

        Messages.Message($"The {(IsChoir ? "Choir's" : "Imperial")} strike force has freed {captive.LabelShort}.", captive, MessageTypeDefOf.NegativeEvent);
    }

    /// <summary>The lord is gone (everyone dead, downed or left): an operation that never ended otherwise was beaten.</summary>
    public override void Cleanup()
    {
        base.Cleanup();
        FinishScouting();
        End(OperationOutcome.Repelled);
    }

    /// <summary>Each scout on its feet notes the colony's doors and traps it can see: within <see cref="ScoutSight"/> cells,
    /// with nothing that blocks sight in between (the door itself doesn't count).</summary>
    private void Look()
    {
        if (Map is not { } map)
        {
            return;
        }

        var doors = map.listerBuildings.allBuildingsColonist.OfType<Building_Door>().ToList();
        var traps = map.listerBuildings.allBuildingsColonist.OfType<Building_Trap>().ToList();
        if (doors.Count == 0 && traps.Count == 0)
        {
            return;
        }

        foreach (var scout in lord.ownedPawns)
        {
            if (!scout.Spawned || scout.Downed || scout.Dead || scout.Map != map)
            {
                continue;
            }

            foreach (var door in doors)
            {
                if (scout.Position.DistanceTo(door.Position) <= ScoutSight
                    && GenSight.LineOfSight(scout.Position, door.Position, map, skipFirstCell: true))
                {
                    scouts.Saw(scout.thingIDNumber, door.Position.x, door.Position.z);
                }
            }

            foreach (var trap in traps)
            {
                if (scout.Position.DistanceTo(trap.Position) <= ScoutSight
                    && GenSight.LineOfSight(scout.Position, trap.Position, map, skipFirstCell: true))
                {
                    scouts.Saw(scout.thingIDNumber, trap.Position.x, trap.Position.z, ScoutLog.Trap);
                }
            }
        }
    }

    /// <summary>The probe is over (everyone gone): the doors its escaped scouts saw become the power's report, nearest
    /// where it came in first, and a letter tells the colony how it went.</summary>
    private void FinishScouting()
    {
        if (!scouting || _scoutingDone || StateFor(power) is not { } state)
        {
            return;
        }

        _scoutingDone = true;
        var lastDay = state.EntrancesDay;
        var report = scouts.Report(staging.x, staging.z);
        var traps = scouts.TrapReport(staging.x, staging.z);
        var (pathCells, straight) = scouts.Escaped.Count > 0 ? Route() : (-1, 0f);
        var killBox = scouts.Escaped.Count > 0 && KillBoxRules.IsKillBox(traps.Count, pathCells, straight);
        if (report.Count > 0)
        {
            state.Learned(report, GenDate.DaysPassed);
        }

        if (report.Count + traps.Count > 0)
        {
            state.LearnedDefences(traps, killBox, GenDate.DaysPassed); // scouts who got close: their word replaces the last
        }

        if (Map is { } here)
        {
            TrapKnowledge.Refresh(here);
        }

        var (label, text) = ScoutText.Letter(IsChoir, scouts.Escaped.Count, report.Count, traps.Count, killBox, lastDay);
        var def = ScoutText.Outcome(scouts.Escaped.Count, report.Count + traps.Count) switch
        {
            ScoutOutcome.Reported => killBox ? LetterDefOf.ThreatBig : LetterDefOf.NegativeEvent,
            ScoutOutcome.SawNothing => LetterDefOf.NeutralEvent,
            _ => LetterDefOf.PositiveEvent,
        };
        LookTargets? targets = Map is { } map && report.Count + traps.Count > 0
            ? new LookTargets(report.Concat(traps).Select(c => new TargetInfo(new IntVec3(c.X, 0, c.Z), map)))
            : null;
        if (IsChoir)
        {
            StoryLetters.ChoirCrisis(label, text, def, targets, record: false);
        }
        else
        {
            StoryLetters.Crisis(label, text, def, targets, record: false);
        }

        if (Prefs.DevMode)
        {
            Log.Message($"[Rim Chronicles] Scouting ({power} {operation}): {scouts.Seen.Count()} door(s) seen, "
                + $"{scouts.SeenTraps.Count()} trap(s) seen, {scouts.Escaped.Count} scout(s) got away, {report.Count} door(s) and "
                + $"{traps.Count} trap(s) reported; route {pathCells} cells against {straight:0} straight; kill box: {(killBox ? "yes" : "no")}.");
        }
    }

    /// <summary>The walk the scouts took: from where they came in to the colony's centre through the doors, in cells
    /// (-1 if there's none), against the straight line. A snaking corridor makes it far longer.</summary>
    private (int Cells, float Straight) Route()
    {
        if (Map is not { } map || SiegeSpotSampler.ColonyCentre(map) is not { } centre || !staging.InBounds(map))
        {
            return (-1, 0f);
        }

        var straight = staging.DistanceTo(centre);
        using var path = map.pathFinder.FindPathNow(staging, centre, TraverseParms.For(TraverseMode.PassDoors));
        return (path is { Found: true } ? path.NodesLeftCount : -1, straight);
    }

    private void SendReserve()
    {
        if (_reserveSent || reserve <= 0 || Map is null || lord.faction is not { } faction)
        {
            return;
        }

        _reserveSent = true;
        if (IsChoir)
        {
            Choir.ChoirOperations.Reinforce(lord, this, reserve, staging);
            return;
        }

        var pawns = OperationSpawner.Force(operation, stage, reserve, faction);
        if (pawns.Count == 0)
        {
            return;
        }

        lord.AddPawns(pawns);
        DropPodUtility.DropThingsNear(staging, Map, pawns, canRoofPunch: false, forbid: false, allowFogged: false, faction: faction);
        Messages.Message($"Imperial reinforcements are dropping in: {pawns.Count} more.", new TargetInfo(staging, Map), MessageTypeDefOf.ThreatBig);
    }

    /// <summary>The squad's shared target: the hunted pawn while it's up and on the map, else the colonist easiest to
    /// bring down (medics first) near the squad. Worked out at most every 250 ticks.</summary>
    public Pawn? Focus()
    {
        var now = Find.TickManager.TicksGame;
        if (now - _focusTick < FocusTicks && (_focus is null || (!_focus.Dead && !_focus.Downed && _focus.Spawned)))
        {
            return _focus;
        }

        _focusTick = now;
        _focus = null;
        if (target is { Dead: false, Downed: false, Spawned: true, IsPrisonerOfColony: false } hunted && hunted.Map == Map && hunted.Faction != lord.faction)
        {
            return _focus = hunted; // never a captive they came to free
        }

        if (Map is null || lord.faction is not { } faction || lord.ownedPawns.Count == 0)
        {
            return null;
        }

        var (view, things) = BattleViewBuilder.For(Map, faction);
        var squad = lord.ownedPawns.Where(p => p.Spawned).Select(p => p.Position).ToList();
        if (squad.Count == 0)
        {
            return null;
        }

        var centre = new Core.Crisis.Pieces.Cell((int)squad.Average(c => c.x), (int)squad.Average(c => c.z));
        _focus = Tactics.FocusTarget(view, BattleSide.Empire, centre) is { } unit && things.TryGetValue(unit.Id, out var thing) ? thing as Pawn : null;
        return _focus;
    }

    public override void ExposeData()
    {
        Scribe_Values.Look(ref operation, "operation", "");
        Scribe_Values.Look(ref stage, "stage");
        Scribe_Values.Look(ref reserve, "reserve");
        Scribe_Values.Look(ref staging, "staging");
        Scribe_References.Look(ref target, "target");
        Scribe_Values.Look(ref dev, "dev");
        Scribe_Values.Look(ref _ended, "ended");
        Scribe_Values.Look(ref _reserveSent, "reserveSent");
        Scribe_Deep.Look(ref siege, "siege");
        Scribe_Deep.Look(ref cluster, "cluster");
        Scribe_Values.Look(ref power, "power", Power.Empire.Id);
        Scribe_Collections.Look(ref commanded, "commanded", LookMode.Reference);
        Scribe_Collections.Look(ref commandedBy, "commandedBy", LookMode.Reference);
        Scribe_Values.Look(ref scouting, "scouting");
        Scribe_Values.Look(ref _scoutingDone, "scoutingDone");
        scouts ??= new ScoutLog();
        Scribe_Collections.Look(ref scouts.Scouts, "scoutIds", LookMode.Value);
        Scribe_Collections.Look(ref scouts.Xs, "scoutXs", LookMode.Value);
        Scribe_Collections.Look(ref scouts.Zs, "scoutZs", LookMode.Value);
        Scribe_Collections.Look(ref scouts.Kinds, "scoutKinds", LookMode.Value);
        Scribe_Values.Look(ref breachWalls, "breachWalls", 0);
        Scribe_Collections.Look(ref scouts.Escaped, "scoutsEscaped", LookMode.Value);
        scouts.Repair();
        operation ??= "";
        power ??= Power.Empire.Id;
        commanded ??= [];
        commandedBy ??= [];
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            for (var i = Math.Min(commanded.Count, commandedBy.Count) - 1; i >= 0; i--)
            {
                if (commanded[i] is null || commandedBy[i] is null)
                {
                    commanded.RemoveAt(i);
                    commandedBy.RemoveAt(i);
                }
            }

            if (commanded.Count != commandedBy.Count)
            {
                commanded.Clear();
                commandedBy.Clear();
            }
        }
    }
}

/// <summary>The crisis assault (and probe, and hunt): soldiers fight with focus fire; psykers and Heralds keep close
/// to a Praetorian, which shields them (crisis spec §5.2: "protect key units").</summary>
public sealed class LordToil_RcAssault : LordToil
{
    private const float EscortRadius = 5f;

    /// <summary>As vanilla's smart raids, the troops keep out of the colony turrets' reach where they can (the map's
    /// avoid grid).</summary>
    public LordToil_RcAssault()
    {
        useAvoidGrid = true;
    }

    public override bool AllowSatisfyLongNeeds => false;

    public override void UpdateAllDuties()
    {
        if (lord.LordJob is LordJob_RcOperation { IsChoir: true } choir)
        {
            Choir.ChoirCommand.UpdateDuties(lord, choir, null);
            return;
        }

        var praetorians = lord.ownedPawns.Where(p => UnitKit.Unit(p.kindDef)?.role == UnitRole.Praetorian && !p.Downed).ToList();
        var next = 0;
        foreach (var pawn in lord.ownedPawns)
        {
            if (pawn.mindState is null)
            {
                continue;
            }

            var role = UnitKit.Unit(pawn.kindDef)?.role;
            if (role is UnitRole.Adept or UnitRole.Herald or UnitRole.Stellarch && praetorians.Count > 0)
            {
                var guard = praetorians[next++ % praetorians.Count];
                pawn.mindState.duty = new PawnDuty(DutyDefOf.Escort, guard, EscortRadius);
            }
            else
            {
                pawn.mindState.duty = new PawnDuty(CrisisDefs.RimChronicles_Assault);
            }
        }
    }

    /// <summary>A guard went down: its psykers and Heralds pick a new one. The Choir's commanders move every 250 ticks.</summary>
    public override void LordToilTick()
    {
        if (lord.LordJob is LordJob_RcOperation { IsChoir: true })
        {
            if (Find.TickManager.TicksGame % 250 == 0)
            {
                UpdateAllDuties();
            }

            return;
        }

        if (Find.TickManager.TicksGame % 250 == 0
            && lord.ownedPawns.Any(p => p.mindState?.duty?.def == DutyDefOf.Escort && p.mindState.duty.focus.Pawn is not { Downed: false, Dead: false, Spawned: true }))
        {
            UpdateAllDuties();
        }
    }
}

/// <summary>
/// A probe (playtest 2026-12-05): its scouts circle the colony on <see cref="ScoutRoute"/>'s ring, just outside its edge,
/// so they see its doors and traps, and shoot only what comes close. Under the assault's orders they wandered, then stood
/// hammering the first wall they reached. The Choir's mechanitors keep their commander AI behind the mechs.
/// </summary>
public sealed class LordToil_RcProbe : LordToil
{
    private const int RefreshTicks = 250;

    private IReadOnlyList<IntVec3>? _ring;
    private int _start;

    public LordToil_RcProbe()
    {
        useAvoidGrid = true;
    }

    public override bool AllowSatisfyLongNeeds => false;

    public override void UpdateAllDuties()
    {
        if (lord.LordJob is not LordJob_RcOperation job || lord.Map is not { } map)
        {
            return;
        }

        var ring = Ring(map, job.staging);
        if (job.IsChoir)
        {
            Choir.ChoirCommand.UpdateDuties(lord, job, null, mech => Duty(ring, mech));
            return;
        }

        foreach (var pawn in lord.ownedPawns.Where(p => p.mindState is not null))
        {
            pawn.mindState.duty = Duty(ring, pawn);
        }
    }

    /// <summary>A new leg every <see cref="ScoutRoute.LegTicks"/>: the duties move on to the next ring point.</summary>
    public override void LordToilTick()
    {
        if (Find.TickManager.TicksGame % RefreshTicks == 0)
        {
            UpdateAllDuties();
        }
    }

    private PawnDuty Duty(IReadOnlyList<IntVec3> ring, Pawn pawn)
    {
        var index = lord.ownedPawns.IndexOf(pawn);
        return new PawnDuty(CrisisDefs.RimChronicles_Scout, ring[ScoutRoute.Leg(Math.Max(0, index), lord.ticksInToil, _start, ring.Count)]);
    }

    /// <summary>The ring round the colony, each point moved to a nearby cell the scouts can stand on and reach (worked
    /// out once a probe; again after a load).</summary>
    private IReadOnlyList<IntVec3> Ring(Map map, IntVec3 entry)
    {
        if (_ring is not null)
        {
            return _ring;
        }

        var centre = Choir.ChoirOperations.ColonyCentre(map);
        var c = new Cell(centre.x, centre.z);
        var buildings = map.listerBuildings.allBuildingsColonist.Select(b => new Cell(b.Position.x, b.Position.z)).ToList();
        var points = ScoutRoute.Ring(c, ScoutRoute.Radius(c, buildings), map.Size.x, map.Size.z);
        _ring = points.Select(p => new IntVec3(p.X, 0, p.Z))
            .Select(p => CellFinder.TryFindRandomCellNear(p, map, 8,
                x => x.Standable(map) && !x.Fogged(map) && map.reachability.CanReach(entry, x, PathEndMode.OnCell, TraverseMode.NoPassClosedDoors),
                out var cell) ? cell : p)
            .ToList();
        _start = ScoutRoute.Nearest(points, new Cell(entry.x, entry.z));
        return _ring;
    }
}

/// <summary>The retreat: everyone leaves the map, and downed crisis units are carried off where no colonist is close
/// (crisis spec §5.2: "carry off their downed when retreating if safe, so captures aren't free"). A force with no way
/// to the map's edge digs out (vanilla only digs then): a Choir retrieval that burrowed up inside the walls, freed its
/// captive and then had no way out used to stand and wander (playtest 2026-12-05).</summary>
public sealed class LordToil_RcRetreat() : LordToil_ExitMap(LocomotionUrgency.Jog, canDig: true, interruptCurrentJob: true)
{
    private const int CarryTicks = 120;
    private const float CarryReach = 30f;
    private const int ExitRefreshTicks = 2500;

    private IntVec3 _exit = IntVec3.Invalid;
    private int _exitTick = -ExitRefreshTicks;

    /// <summary>Digs out along one shared route when walled in (<see cref="JobGiver_RcDigOut"/>), else vanilla's exit.</summary>
    public override DutyDef ExitDuty => CrisisDefs.RimChronicles_Retreat;

    /// <summary>
    /// The one map-edge cell a walled-in force digs toward (playtest 2026-12-05): each pawn picking its own exit had them
    /// hammering different walls. Found from the force's first standing pawn, through walls, and kept for a while so the
    /// route doesn't wander.
    /// </summary>
    public IntVec3 SharedExit(Pawn asker)
    {
        var now = Find.TickManager.TicksGame;
        if (_exit.IsValid && now - _exitTick < ExitRefreshTicks)
        {
            return _exit;
        }

        var leader = lord.ownedPawns.Where(p => p.Spawned && !p.Downed && p.Map == asker.Map).OrderBy(p => p.thingIDNumber).FirstOrDefault() ?? asker;
        if (RCellFinder.TryFindBestExitSpot(leader, out var spot, TraverseMode.PassAllDestroyableThings))
        {
            _exit = spot;
            _exitTick = now;
        }

        return _exit;
    }

    public override void LordToilTick()
    {
        base.LordToilTick();
        if (Find.TickManager.TicksGame % CarryTicks != 0 || lord.Map is not { } map || lord.faction is not { } faction)
        {
            return;
        }

        var (view, _) = BattleViewBuilder.For(map, faction);
        var carriers = lord.ownedPawns.Where(p => p.Spawned && !p.Downed && p.carryTracker?.CarriedThing is null
            && p.CurJobDef != JobDefOf.CarryDownedPawnToExit && p.CurJobDef != JobDefOf.Kidnap).ToList();
        Kidnap(map, carriers);
        foreach (var downed in map.mapPawns.SpawnedPawnsInFaction(faction).Where(p => p.Downed && !p.Dead && UnitKit.Unit(p.kindDef) is not null).ToList())
        {
            if (carriers.Count == 0)
            {
                return;
            }

            if (view.Find(downed.thingIDNumber) is not { } unit || !Tactics.SafeToCarry(view, unit))
            {
                continue;
            }

            var carrier = carriers.Where(c => c.Position.DistanceTo(downed.Position) <= CarryReach
                    && c.CanReserveAndReach(downed, PathEndMode.Touch, Danger.Deadly))
                .OrderBy(c => c.Position.DistanceTo(downed.Position)).FirstOrDefault();
            if (carrier is null || !RCellFinder.TryFindBestExitSpot(carrier, out var exit))
            {
                continue;
            }

            carrier.jobs.StartJob(JobMaker.MakeJob(JobDefOf.CarryDownedPawnToExit, downed, exit), JobCondition.InterruptForced);
            carriers.Remove(carrier);
        }
    }

    /// <summary>Retrieval: a downed defector it came for is carried off the map, kidnapped as vanilla raiders kidnap.</summary>
    private void Kidnap(Map map, List<Pawn> carriers)
    {
        if (lord.LordJob is not LordJob_RcOperation { operation: CrisisOperations.Retrieval, target: { Downed: true, Dead: false, Spawned: true } defector }
            || defector.Map != map || defector.Faction != Faction.OfPlayer || carriers.Count == 0
            || lord.ownedPawns.Any(p => p.CurJobDef == JobDefOf.Kidnap))
        {
            return;
        }

        var carrier = carriers.Where(c => c.CanReserveAndReach(defector, PathEndMode.OnCell, Danger.Deadly)).OrderBy(c => c.Position.DistanceTo(defector.Position)).FirstOrDefault();
        if (carrier is null || !RCellFinder.TryFindBestExitSpot(carrier, out var exit))
        {
            return;
        }

        var job = JobMaker.MakeJob(JobDefOf.Kidnap, defector, exit);
        job.count = 1;
        carrier.jobs.StartJob(job, JobCondition.InterruptForced);
        carriers.Remove(carrier);
    }
}

/// <summary>Fights like vanilla's raiders, but the whole squad shoots the same target when it can: the lord's focus
/// (crisis spec §5.2: focus fire).</summary>
public sealed class JobGiver_RcFocusFire : JobGiver_AIFightEnemies
{
    protected override Thing FindAttackTarget(Pawn pawn)
    {
        if (pawn.GetLord()?.LordJob is LordJob_RcOperation operation && operation.Focus() is { } focus
            && focus.Map == pawn.Map && pawn.Position.DistanceTo(focus.Position) <= targetAcquireRadius)
        {
            return focus;
        }

        return base.FindAttackTarget(pawn);
    }
}

[DefOf]
public static class CrisisDefs
{
    public static DutyDef RimChronicles_Assault = null!;

    /// <summary>A Choir mechanitor's duty (W7): hold and shoot from the spot the commander AI picks.</summary>
    public static DutyDef RimChronicles_Command = null!;

    /// <summary>A probe's scout (playtest 2026-12-05): circle the colony looking, fight only what comes close.</summary>
    public static DutyDef RimChronicles_Scout = null!;

    /// <summary>The retreat (playtest 2026-12-05): dig out along one shared route when walled in, else leave as vanilla.</summary>
    public static DutyDef RimChronicles_Retreat = null!;

    static CrisisDefs() => DefOfHelper.EnsureInitializedInCtor(typeof(CrisisDefs));
}

/// <summary>Dev Mode: what each power's scouts know about the colony, and what a probe under way has seen so far.</summary>
public static class ScoutingDebug
{
    private const int Frames = 600;

    [DebugAction("Rim Chronicles", "Crisis: report a kill box (Empire)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    public static void KillBoxEmpire() => ReportKillBox(Power.Empire);

    [DebugAction("Rim Chronicles", "Choir crisis: report a kill box", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    public static void KillBoxChoir() => ReportKillBox(Power.Choir);

    /// <summary>As if the power's scouts got away having seen every trap on the map and a kill box: for testing sieges,
    /// strikes and breaching without a probe.</summary>
    private static void ReportKillBox(Power power)
    {
        if (RimChroniclesGameComponent.Current is not { } component || Find.CurrentMap is not { } map)
        {
            return;
        }

        var traps = map.listerBuildings.allBuildingsColonist.OfType<Building_Trap>().Select(t => (t.Position.x, t.Position.z)).ToList();
        component.CrisisOf(power).LearnedDefences(traps, killBox: true, GenDate.DaysPassed);
        TrapKnowledge.Refresh(map);
        Messages.Message($"Rim Chronicles: {power} now knows {Math.Min(traps.Count, CrisisState.MaxTraps)} trap(s) and a kill box.",
            MessageTypeDefOf.TaskCompletion, historical: false);
    }

    [DebugAction("Rim Chronicles", "Crisis: show scouting report", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    public static void Show()
    {
        if (RimChroniclesGameComponent.Current is not { } component || Find.CurrentMap is not { } map)
        {
            return;
        }

        var today = GenDate.DaysPassed;
        var lines = new List<string>();
        foreach (var (name, state) in new[] { ("The Empire", component.Crisis), ("The Hollow Choir", component.ChoirCrisis) })
        {
            lines.Add(state.EntrancesDay < 0
                ? $"{name}: no report."
                : $"{name}: {state.Entrances.Count} door(s), reported on day {state.EntrancesDay} ({today - state.EntrancesDay} day(s) ago).");
            foreach (var e in state.Entrances)
            {
                lines.Add($"  door at ({e.X}, {e.Z})");
                map.debugDrawer.FlashCell(new IntVec3(e.X, 0, e.Z), 0.5f, name == "The Empire" ? "E door" : "C door", Frames);
            }

            var power = name == "The Empire" ? Power.Empire : Power.Choir;
            var standing = KillBoxTargets.KnownTraps(map, power);
            lines.Add(state.TrapsDay < 0
                ? "  traps: none reported."
                : $"  traps: {state.Traps.Count} reported on day {state.TrapsDay}, {standing.Count} still standing; kill box: {(state.KillBox ? "yes" : "no")}.");
            foreach (var t in standing)
            {
                map.debugDrawer.FlashCell(t.Position, 0.1f, "trap", Frames);
            }

            if (KillBoxTargets.BreachWall(map, power) is { } wall)
            {
                lines.Add($"  wall to break: {wall.LabelShort} at {wall.Position}.");
                map.debugDrawer.FlashCell(wall.Position, 0f, "BREACH", Frames);
            }
        }

        foreach (var job in map.lordManager.lords.Select(l => l.LordJob).OfType<LordJob_RcOperation>().Where(j => j.scouting))
        {
            lines.Add("");
            lines.Add($"Probe under way ({job.power}, {job.operation}): {job.scouts.Seen.Count()} door(s) and {job.scouts.SeenTraps.Count()} trap(s) seen so far.");
            foreach (var id in job.scouts.Scouts.Distinct())
            {
                lines.Add($"  scout {id}: saw {job.scouts.SeenBy(id)}{(job.scouts.Escaped.Contains(id) ? ", got away" : "")}");
            }

            lines.Add($"  got away: {job.scouts.Escaped.Count}; would report {job.scouts.Report(job.staging.x, job.staging.z).Count} door(s) now.");
            foreach (var (x, z) in job.scouts.Seen.Concat(job.scouts.SeenTraps))
            {
                map.debugDrawer.FlashCell(new IntVec3(x, 0, z), 0.9f, "seen", Frames);
            }
        }

        foreach (var job in map.lordManager.lords.Select(l => l.LordJob).OfType<LordJob_RcOperation>().Where(j => j.breachWalls == 1))
        {
            lines.Add("");
            lines.Add($"Breaching assault ready: {job.operation} ({job.power}) will cut through the walls toward the colony's centre.");
        }

        Find.WindowStack.Add(new Dialog_MessageBox(string.Join("\n", lines)));
    }
}

/// <summary>
/// A retreating pawn with no way to the map's edge breaks the first wall on its way to the force's shared exit
/// (<see cref="LordToil_RcRetreat.SharedExit"/>), so the whole force opens one gap; with a way out it gives nothing and
/// vanilla's exit job takes over.
/// </summary>
public sealed class JobGiver_RcDigOut : ThinkNode_JobGiver
{
    protected override Job? TryGiveJob(Pawn pawn)
    {
        if (pawn.Downed || !pawn.Spawned || pawn.CanReachMapEdge() || pawn.GetLord()?.CurLordToil is not LordToil_RcRetreat retreat)
        {
            return null;
        }

        var exit = retreat.SharedExit(pawn);
        if (!exit.IsValid)
        {
            return null;
        }

        using var path = pawn.Map.pathFinder.FindPathNow(pawn.Position, exit, TraverseParms.For(pawn, Danger.Deadly, TraverseMode.PassAllDestroyableThings));
        if (path is null || !path.Found)
        {
            return null;
        }

        if (path.FirstBlockingBuilding(out var before, pawn) is { } blocker
            && DigUtility.PassBlockerJob(pawn, blocker, before, canMineMineables: true, canMineNonMineables: true) is { } dig)
        {
            return dig;
        }

        var go = JobMaker.MakeJob(JobDefOf.Goto, exit);
        go.exitMapOnArrival = true;
        go.locomotionUrgency = LocomotionUrgency.Jog;
        go.expiryInterval = 250;
        go.checkOverrideOnExpire = true;
        return go;
    }
}
