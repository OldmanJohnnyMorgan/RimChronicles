using LudeonTK;
using RimChronicles.Core.News;
using RimChronicles.Core.Plots.SilentPress;
using RimChronicles.Game.Engine;
using RimChronicles.Game.Quests;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI.Group;

namespace RimChronicles.Game.News;

/// <summary>
/// The reporter's visit as a hosting quest (2026-12-01): instead of dropping by, the correspondent asks to be hosted
/// for <see cref="Hosting.StayDays"/> days. Hosted safely: a glowing review. Hurt, arrested or sent away: a negative
/// editorial. Refused (the offer lapses): a hostile one. Each sets the next bulletins' voice and is kept as a field
/// report. No offer while Silent Press runs. Main thread only.
/// </summary>
public static class ReporterHosting
{
    public const string ScriptDef = "RimChronicles_ReporterHosting";
    public const string ReporterVar = "rcReporter";

    private static string Colony => Faction.OfPlayer.Name;

    /// <summary>The reporter's pronoun ("she" for every reporter since 2026-12-01; older saves keep theirs).</summary>
    public static string Pronoun(Pawn? pawn) => pawn?.gender switch { Gender.Male => "he", Gender.Female => "she", _ => "they" };

    /// <summary>Offers the hosting quest. False if it can't be offered now (try again tomorrow).</summary>
    public static bool TryOffer(RimChroniclesGameComponent component)
    {
        var desk = component.Desk;
        if (desk.HostingQuestId >= 0 || desk.Reporter.Status != ReporterStatus.Active || SilentPressRunning(component)
            || component.ReporterPawn is not { Dead: false, Spawned: false } pawn || !pawn.IsWorldPawn()
            || pawn.Faction is not { } faction || faction.IsPlayer || faction.HostileTo(Faction.OfPlayer) || Find.AnyPlayerHomeMap is null)
        {
            return false;
        }

        var r = desk.Reporter;
        var quest = QuestStarter.OfferUnlinked("reporter", ScriptDef, $"Host {r.Name} of {r.Outlet}",
            Hosting.OfferText(r.Name, r.Outlet, Colony, Pronoun(pawn)), slate => slate.Set(ReporterVar, pawn));
        if (quest is null)
        {
            return false;
        }

        desk.Offered(GenDate.DaysPassed, quest.id, Colony);
        return true;
    }

    /// <summary>Called daily: an offer that lapsed is a refusal; a quest that vanished without an outcome comes to nothing.</summary>
    public static void Daily(RimChroniclesGameComponent component)
    {
        var desk = component.Desk;
        if (desk.HostingQuestId < 0)
        {
            return;
        }

        var quest = Find.QuestManager.QuestsListForReading.FirstOrDefault(q => q.id == desk.HostingQuestId);
        if (quest is null)
        {
            Finish(component, HostingOutcome.Void);
        }
        else if (quest.State == QuestState.EndedOfferExpired)
        {
            Finish(component, HostingOutcome.Refused);
        }
        else if (quest.State is QuestState.EndedInvalid or QuestState.EndedUnknownOutcome)
        {
            Finish(component, HostingOutcome.Void);
        }
    }

    /// <summary>Records how the visit ended, once: the editorial (as news), the bulletins' voice, goodwill and a letter.</summary>
    public static void Finish(RimChroniclesGameComponent component, HostingOutcome outcome)
    {
        var desk = component.Desk;
        var pawn = component.ReporterPawn;
        var pronoun = Pronoun(pawn);
        var today = GenDate.DaysPassed;
        if (desk.HostingEnded(outcome, today, Colony, pronoun) is not { } report || outcome == HostingOutcome.Void)
        {
            return;
        }

        var faction = StoryLetters.FactionNamed(desk.Reporter.Faction);
        var editorial = Hosting.Editorial(outcome, report.Reporter, report.Outlet, Colony, pronoun);
        component.News.Add(new NewsEvent(today, NewsKind.ReporterEditorial, editorial, desk.Reporter.Faction));
        if (faction is not null && Hosting.Goodwill(outcome) is var goodwill and not 0)
        {
            faction.TryAffectGoodwillWith(Faction.OfPlayer, goodwill, canSendMessage: true, canSendHostilityLetter: false);
        }

        var (label, def) = outcome switch
        {
            HostingOutcome.Hosted => ($"{report.Outlet.CapitalizeFirst()}: a glowing review", LetterDefOf.PositiveEvent),
            HostingOutcome.Refused => ($"{report.Outlet.CapitalizeFirst()}: a hostile editorial", LetterDefOf.NegativeEvent),
            _ => ($"{report.Outlet.CapitalizeFirst()}: a negative editorial", LetterDefOf.NegativeEvent),
        };
        StoryLetters.Send(label, $"{editorial.CapitalizeFirst()}.\n\nThe next bulletins will read accordingly.", def,
            pawn is { Spawned: true } ? new LookTargets(pawn) : null, faction);
        if (Prefs.DevMode)
        {
            Log.Message($"[Rim Chronicles] Reporter hosting: {outcome}; {Hosting.ToneBulletins(outcome)} bulletins in its voice.");
        }
    }

    /// <summary>Adds a moment to the visit's field report.</summary>
    public static void Moment(RimChroniclesGameComponent component, string text) =>
        component.Desk.CurrentReport?.Moments.Add($"Day {GenDate.DaysPassed}: {text}");

    private static bool SilentPressRunning(RimChroniclesGameComponent component) =>
        component.Plots.Active.Any(p => p.Template == SilentPressArc.TemplateId);

    [DebugAction("Rim Chronicles", "Reporter: show field reports", allowedGameStates = AllowedGameStates.Playing)]
    public static void DevShowReports()
    {
        if (RimChroniclesGameComponent.Current is not { } component)
        {
            return;
        }

        var desk = component.Desk;
        var lines = new List<string>
        {
            $"Hosting quest: {(desk.HostingQuestId >= 0 ? $"#{desk.HostingQuestId}" : "none")}. Editorial voice for {desk.Reporter.ColdBulletinsLeft} more bulletin(s)"
            + (desk.Reporter.ColdBulletinsLeft > 0 ? $": \"{desk.Reporter.ColdPersona}\"" : "") + ".",
            "",
        };
        foreach (var r in desk.FieldReports)
        {
            lines.Add($"Offered day {r.OfferDay}, stay {r.StartDay}–{r.EndDay}: {r.Reporter} of {r.Outlet}: {r.Outcome}");
            lines.AddRange(r.Moments.Select(m => $"    {m}"));
        }

        if (desk.FieldReports.Count == 0)
        {
            lines.Add("No visits yet.");
        }

        Find.WindowStack.Add(new Dialog_MessageBox(string.Join("\n", lines)));
    }
}

/// <summary>The hosting quest: the reporter as the colony's guest. It needs the reporter in the slate, so it only
/// generates from <see cref="ReporterHosting.TryOffer"/>.</summary>
public sealed class QuestNode_Root_ChroniclesHosting : QuestNode_Root_Chronicles
{
    protected override bool TestRunInt(Slate slate) => base.TestRunInt(slate) && slate.Get<Pawn>(ReporterHosting.ReporterVar) is not null;

    protected override void Build(Quest quest, Slate slate) =>
        quest.AddPart(new QuestPart_ChroniclesHosting { inSignalEnable = quest.InitiateSignal, reporter = slate.Get<Pawn>(ReporterHosting.ReporterVar) });
}

/// <summary>Runs the stay once the quest is accepted: brings the reporter in, watches over her, offers "send away", and
/// ends the quest with the visit's outcome.</summary>
public sealed class QuestPart_ChroniclesHosting : QuestPartActivable
{
    private const int CheckTicks = 250;

    public Pawn? reporter;
    private int _startTick = -1;
    private bool _raidNoted;

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
    {
        get
        {
            if (reporter is not null)
            {
                yield return reporter;
            }
        }
    }

    protected override void Enable(SignalArgs receivedArgs)
    {
        base.Enable(receivedArgs);
        if (RimChroniclesGameComponent.Current is not { } component || reporter is not { Dead: false } pawn || Spawned(pawn) is false)
        {
            End(HostingOutcome.Void, QuestEndOutcome.Unknown);
            return;
        }

        if (component.Desk.CurrentReport is { } report)
        {
            report.StartDay = GenDate.DaysPassed;
        }

        ReporterHosting.Moment(component, $"{pawn.LabelShort} arrived at {Faction.OfPlayer.Name}");
        _startTick = Find.TickManager.TicksGame;
    }

    /// <summary>Walks the reporter in as a guest for the stay. False if she can't come.</summary>
    private static bool Spawned(Pawn pawn)
    {
        if (pawn.Spawned || !pawn.IsWorldPawn() || pawn.Faction is not { } faction || faction.IsPlayer || faction.HostileTo(Faction.OfPlayer)
            || Find.AnyPlayerHomeMap is not { } map || !RCellFinder.TryFindRandomPawnEntryCell(out var entry, map, CellFinder.EdgeRoadChance_Neutral))
        {
            return false;
        }

        GenSpawn.Spawn(pawn, CellFinder.RandomClosewalkCellNear(entry, map, 5), map);
        if (!RCellFinder.TryFindRandomSpotJustOutsideColony(pawn, out var chillSpot))
        {
            chillSpot = map.Center;
        }

        LordMaker.MakeNewLord(faction, new LordJob_VisitColony(faction, chillSpot, Hosting.StayDays * GenDate.TicksPerDay), map, [pawn]);
        return true;
    }

    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (Find.TickManager.TicksGame % CheckTicks != 0 || reporter is not { } pawn || RimChroniclesGameComponent.Current is not { } component)
        {
            return;
        }

        if (pawn.Dead)
        {
            // Killed by the colony: Silent Press answers it, not an editorial.
            End(component.Desk.Reporter.Status == ReporterStatus.Silenced ? HostingOutcome.Void : HostingOutcome.Failed, QuestEndOutcome.Fail);
            return;
        }

        if (pawn.Downed || pawn.IsPrisonerOfColony || component.Desk.Reporter.LastColonyHarmTick >= _startTick)
        {
            ReporterHosting.Moment(component, pawn.IsPrisonerOfColony ? "the colony arrested her" : pawn.Downed ? "she was downed" : "the colony hurt her");
            End(HostingOutcome.Failed, QuestEndOutcome.Fail);
            return;
        }

        if (pawn.MapHeld is { } map && !_raidNoted && GenHostility.AnyHostileActiveThreatToPlayer(map))
        {
            _raidNoted = true;
            ReporterHosting.Moment(component, "a raid hit the colony while she was there");
        }

        if (!pawn.Spawned && _startTick >= 0 && PawnUtility.IsKidnappedPawn(pawn))
        {
            ReporterHosting.Moment(component, "raiders carried her off");
            End(HostingOutcome.Failed, QuestEndOutcome.Fail);
            return;
        }

        if (!pawn.Spawned && _startTick >= 0)
        {
            ReporterHosting.Moment(component, "she left safely");
            End(HostingOutcome.Hosted, QuestEndOutcome.Success);
        }
    }

    public override IEnumerable<Gizmo> ExtraGizmos(ISelectable target)
    {
        if (target != reporter || reporter is not { Spawned: true, Dead: false } pawn || State != QuestPartState.Enabled)
        {
            yield break;
        }

        yield return new Command_Action
        {
            defaultLabel = $"Send {pawn.LabelShort} away",
            defaultDesc = $"Ask {pawn.LabelShort} to leave before the stay is over. {pawn.Faction?.Name ?? "Her outlet"} will print a negative editorial.",
            icon = TexCommand.ReleaseAnimals,
            action = () => SendAway(pawn),
        };
    }

    private void SendAway(Pawn pawn)
    {
        if (RimChroniclesGameComponent.Current is { } component)
        {
            ReporterHosting.Moment(component, "the colony sent her away early");
        }

        pawn.GetLord()?.RemovePawn(pawn);
        if (pawn.Faction is { } faction && pawn.MapHeld is { } map)
        {
            LordMaker.MakeNewLord(faction, new LordJob_ExitMapBest(Verse.AI.LocomotionUrgency.Walk), map, [pawn]);
        }

        End(HostingOutcome.Cancelled, QuestEndOutcome.Fail);
    }

    private void End(HostingOutcome outcome, QuestEndOutcome questOutcome)
    {
        if (State != QuestPartState.Enabled)
        {
            return;
        }

        Complete();
        if (RimChroniclesGameComponent.Current is { } component)
        {
            ReporterHosting.Finish(component, outcome);
        }

        quest.End(questOutcome, sendLetter: false);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref reporter, "reporter");
        Scribe_Values.Look(ref _startTick, "startTick", -1);
        Scribe_Values.Look(ref _raidNoted, "raidNoted");
    }
}
