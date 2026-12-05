using RimChronicles.Core.Powers;
using LudeonTK;
using RimChronicles.Core.Crisis;
using RimChronicles.Core.Crisis.Captives;
using RimChronicles.Core.Crisis.Sites;
using RimChronicles.Core.News;
using RimChronicles.Game.Crisis.Pieces;
using RimChronicles.Game.Crisis.Sites;
using RimChronicles.Game.Crisis.Units;
using RimChronicles.Game.Empire;
using RimChronicles.Game.Engine;
using RimChronicles.Game.Quests;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace RimChronicles.Game.Crisis.Captives;

/// <summary>An intel item (crisis spec §5.6, XML): who can give it up, what it does, and when it goes stale.</summary>
public sealed class IntelDef : Def
{
    public List<CaptiveRank> ranks = [];
    public IntelEffect effect;
    public int expiryDays;
    public float weight = 1;

    /// <summary>Whose secret it is: <c>empire</c> (the default) or <c>choir</c>.</summary>
    public string power = Power.Empire.Id;

    public IntelSpec ToCore() => new(defName, ranks ?? [], effect, expiryDays, weight) { Label = label ?? defName, Power = power ?? Power.Empire.Id };

    /// <summary>A power's intel items: what its captives can give up.</summary>
    public static List<IntelSpec> For(string power) =>
        DefDatabase<IntelDef>.AllDefsListForReading.Where(d => (d.power ?? Power.Empire.Id) == power).Select(d => d.ToCore()).ToList();
}

/// <summary>
/// Captives, defectors and intel in the game (crisis C10; the Choir's since the playtest of 2026-12-05): whose captive a
/// prisoner is (the Empire's or the Choir's) and of what rank, recording
/// captures, recruitments, releases and harsh treatment, and applying intel (Core's <see cref="IntelEffects"/>, plus
/// the parts that need the world: offering a site as a quest, counting a garrison). Main thread only.
/// </summary>
public static class CaptiveOps
{
    public static CrisisState? State => RimChroniclesGameComponent.Current?.Crisis;

    private static readonly HarmonyLib.AccessTools.FieldRef<Pawn_GuestTracker, List<PrisonerInteractionModeDef>> NonExclusive =
        HarmonyLib.AccessTools.FieldRefAccess<Pawn_GuestTracker, List<PrisonerInteractionModeDef>>("enabledNonExclusiveInteractions");

    /// <summary>
    /// Saves from before the playtest of 2026-12-05 had interrogation as a checkbox: a prisoner with it ticked keeps it
    /// in vanilla's checkbox list, where the tab no longer shows it. Moves it to the prisoner's mode (if they were only
    /// being held) or drops it. Runs on load.
    /// </summary>
    public static void MigrateInterrogateMode()
    {
        if (DefDatabase<PrisonerInteractionModeDef>.GetNamedSilentFail("RimChronicles_Interrogate") is not { } mode)
        {
            return;
        }

        foreach (var pawn in Find.Maps.SelectMany(m => m.mapPawns.AllPawns).Where(p => p.guest is not null))
        {
            var list = NonExclusive(pawn.guest);
            if (list is null || !list.Remove(mode))
            {
                continue;
            }

            if (pawn.guest.ExclusiveInteractionMode == PrisonerInteractionModeDefOf.MaintainOnly)
            {
                pawn.guest.SetExclusiveInteraction(mode);
            }
        }
    }

    /// <summary>Either crisis is on: captives are recorded for whichever power they belong to.</summary>
    public static bool Available => CrisisDriver.Available || Choir.ChoirCrisisDriver.Available;

    public static CaptiveRank RankOf(Pawn? pawn) => UnitKit.Unit(pawn?.kindDef) is { } unit ? CaptiveRules.RankOf(unit.role) : CaptiveRank.None;

    /// <summary>Whose captive the pawn is (<c>empire</c> or <c>choir</c>), or null if they know nothing.</summary>
    public static string? PowerOf(Pawn? pawn) => UnitKit.Unit(pawn?.kindDef) is { } unit ? CaptiveRules.PowerOf(unit.role) : null;

    public static bool IsChoir(string? power) => power == Power.Choir.Id;

    /// <summary>The crisis state that keeps a power's captives and intel.</summary>
    public static CrisisState? StateFor(string? power) => power is null ? null
        : IsChoir(power) ? RimChroniclesGameComponent.Current?.ChoirCrisis : RimChroniclesGameComponent.Current?.Crisis;

    private static Faction? FactionOf(string? power) => IsChoir(power) ? Choir.ChoirCrisisDriver.Faction : EmpireDriver.EmpireFaction;

    private static void Letter(string? power, string label, string text, LetterDef def, LookTargets? look)
    {
        if (IsChoir(power))
        {
            StoryLetters.ChoirCrisis(label, text, def, look);
        }
        else
        {
            StoryLetters.Crisis(label, text, def, look, EmpireDriver.EmpireFaction);
        }
    }

    /// <summary>The colony holds an Imperial captive, or a defector still with the colony (Retrieval is allowed).</summary>
    public static bool HoldsAny() => Held().Any();

    /// <summary>Every captive and defector the colony holds, captives first, then by rank (highest first).</summary>
    public static IEnumerable<Pawn> Held()
    {
        var state = State;
        return Find.Maps.Where(m => m.IsPlayerHome)
            .SelectMany(m => m.mapPawns.AllPawnsSpawned)
            .Where(p => !p.Dead && ((p.IsPrisonerOfColony && PowerOf(p) == Power.Empire.Id)
                || (p.IsColonist && state?.IsDefector(p.ThingID) == true)))
            .OrderByDescending(p => p.IsPrisonerOfColony).ThenByDescending(p => (int)RankOf(p)).ThenBy(p => p.thingIDNumber);
    }

    /// <summary>The record for a captive, in their power's crisis, made the first time it's needed.</summary>
    public static CaptiveRecord? Record(Pawn pawn) =>
        RankOf(pawn) is var rank && rank != CaptiveRank.None && StateFor(PowerOf(pawn)) is { } state
            ? state.Captured(pawn.ThingID, pawn.LabelShort, rank, GenDate.DaysPassed)
            : null;

    public static void Captured(Pawn pawn)
    {
        if (Record(pawn) is not { } record)
        {
            return;
        }

        var power = PowerOf(pawn);
        Messages.Message($"{pawn.LabelShort} is {Who(power, record.Rank)}. Choose \"interrogate for intel\" in their prisoner tab to question them; "
            + $"while they're held, {(IsChoir(power) ? "the Choir" : "the Empire")} may come for them.", pawn, MessageTypeDefOf.NeutralEvent);
    }

    /// <summary>A captive joined the colony: after interrogation, they're a defector (and the Empire hears of it).</summary>
    public static void Recruited(Pawn pawn)
    {
        var power = PowerOf(pawn);
        if (StateFor(power) is not { } state || state.Recruited(pawn.ThingID, GenDate.DaysPassed) is not { } defector)
        {
            return;
        }

        var choir = IsChoir(power);
        Letter(power, choir ? "A Choir mechanitor defects" : "An Imperial defects",
            $"{pawn.LabelShort}, once {Who(power, defector.Rank)}, has joined {Faction.OfPlayer.Name}. {(choir ? "The Choir" : "The Empire")} won't forget it: "
            + "while they're with the colony, it may send a strike force to take them back.",
            LetterDefOf.PositiveEvent, pawn);
        RimChroniclesGameComponent.Current?.News.Add(new NewsEvent(GenDate.DaysPassed, (choir ? Power.Choir : Power.Empire).NewsKind,
            $"{Capital(Who(power, defector.Rank))} defected to {Faction.OfPlayer.Name}", FactionOf(power)?.Name ?? ""));
    }

    /// <summary>A captive let go: a little goodwill and a cheaper next operation.</summary>
    public static void Released(Pawn pawn)
    {
        var power = PowerOf(pawn);
        if (RankOf(pawn) == CaptiveRank.None || StateFor(power) is not { } state)
        {
            return;
        }

        state.Release();
        FactionOf(power)?.TryAffectGoodwillWith(Faction.OfPlayer, CaptiveRules.ReleaseGoodwill, canSendMessage: true, canSendHostilityLetter: false);
        Messages.Message($"Word of {pawn.LabelShort}'s release reaches {(IsChoir(power) ? "the Choir" : "the Empire")}: its next operation will be a little lighter.",
            MessageTypeDefOf.PositiveEvent);
    }

    public static void Executed(Pawn pawn) => Harsh(pawn, s => s.Executed++);

    public static void Harvested(Pawn pawn) => Harsh(pawn, s => s.Harvested++);

    public static void Enslaved(Pawn pawn) => Harsh(pawn, s => s.Enslaved++);

    /// <summary>Executions, harvests and enslavements of captives are counted for the director (C11), in their power's crisis.</summary>
    private static void Harsh(Pawn pawn, Action<CrisisState> count)
    {
        if (RankOf(pawn) != CaptiveRank.None && StateFor(PowerOf(pawn)) is { } state)
        {
            count(state);
        }
    }

    /// <summary>Applies an intel item and tells the player what it gave: Core's effect on the crisis, then a revealed
    /// site or a garrison count where the item calls for one.</summary>
    public static void Learn(IntelSpec intel, string source, LookTargets? look = null)
    {
        if (RimChroniclesGameComponent.Current is not { } component)
        {
            return;
        }

        var choir = IsChoir(intel.Power);
        var state = choir ? component.ChoirCrisis : component.Crisis;
        var context = choir ? Choir.ChoirCrisisDriver.Context(component) : CrisisDriver.Context(component);
        var outcome = IntelEffects.Apply(intel, state, context, GenDate.DaysPassed, Rand.Value);
        var text = outcome.Text;
        // A site the intel points at is offered as the same quest the sabotage job gives (playtest 2026-12-05: "make
        // intel offer the quest directly"), with its reward; destroying it counts as any site's destruction does.
        if (outcome.RevealSite is { } archetype)
        {
            text += SiteOffers.Usable(intel.Power).FirstOrDefault(d => d.archetype == archetype) is { } def && OfferSite(component, def, intel.Power) is not null
                ? $" A quest to destroy the {def.label} is offered: see the Quests tab."
                : " But no place for the site could be found.";
        }

        if (outcome.RevealGarrison)
        {
            var whose = choir ? "Choir" : "Imperial";
            text = Garrison(intel.Power)
                ?? (PickSite(component, intel.Power) is { } def && OfferSite(component, def, intel.Power) is not null
                    ? $"They gave up where {Find.ActiveLanguageWorker.WithIndefiniteArticle(def.label)} of the {whose} stands, and how it's held. A quest to destroy it is offered: see the Quests tab."
                    : $"They gave up the size of {(choir ? "a" : "an")} {whose} garrison, but the colony knows of no {whose} site to use it on.");
        }

        state.Intel[^1].Text = text;
        Letter(intel.Power, $"Intel: {intel.Label}", $"{source}\n\n{text}", LetterDefOf.PositiveEvent, look ?? LookTargets.Invalid);
    }

    /// <summary>The power's intel items that would do something now (playtest 2026-12-05): Core's checks, plus a known
    /// site for a garrison and a site to reveal for a relay or resonator.</summary>
    public static List<IntelSpec> UsefulIntel(string power)
    {
        if (RimChroniclesGameComponent.Current is not { } component)
        {
            return [];
        }

        var choir = IsChoir(power);
        var state = choir ? component.ChoirCrisis : component.Crisis;
        var context = choir ? Choir.ChoirCrisisDriver.Context(component) : CrisisDriver.Context(component);
        var today = GenDate.DaysPassed;
        return IntelDef.For(power).Where(i => IntelEffects.Useful(i, state, context, today) && i.Effect switch
        {
            IntelEffect.Garrison => KnownSites(power).Count > 0 || PickSite(component, power) is not null,
            IntelEffect.RelayLocation => SiteOffers.Usable(power).Any(d => d.archetype == (choir ? "Resonator" : "PsychicRelay")),
            _ => true,
        }).ToList();
    }

    /// <summary>A site the crisis stage allows now that intel could point at (not a holding's garrison), or null.</summary>
    private static SiteArchetypeDef? PickSite(RimChroniclesGameComponent component, string power)
    {
        if (FactionOf(power) is not { } faction)
        {
            return null;
        }

        var allowed = SiteOffers.Allowed(component, faction).Where(a => !a.NeedsHolding).ToList();
        var picked = Core.Crisis.Sites.SiteArchetypes.Pick(allowed, Rand.Value);
        return picked is null ? null : SiteOffers.Usable(power).FirstOrDefault(d => d.archetype == picked.Name);
    }

    /// <summary>Offers the site as a quest of its own, like the sabotage job's (<see cref="QuestOffers.ImperialSite"/>),
    /// but owned by no plot. Null if it couldn't be generated.</summary>
    private static Quest? OfferSite(RimChroniclesGameComponent component, SiteArchetypeDef def, string power)
    {
        if (FactionOf(power) is not { } faction)
        {
            return null;
        }

        var whose = IsChoir(power) ? "the Choir's" : "the Empire's";
        var quest = QuestStarter.OfferUnlinked("intel", "RimChronicles_ImperialSite", $"Destroy the {def.label}",
            $"A prisoner gave up where {faction.Name} keeps {Find.ActiveLanguageWorker.WithIndefiniteArticle(def.label)}: {def.description}. "
            + $"Destroy its objective before the site is moved, and {whose} war effort falters.\n\nDestroying it counts as a job won against {faction.Name}.", slate =>
            {
                slate.Set(QuestNode_Root_ChroniclesImperialSite.ArchetypeVar, def);
                slate.Set(QuestNode_Root_ChroniclesImperialSite.FactionVar, faction);
                slate.Set(QuestNode_Root_ChroniclesSite.RewardVar, Core.Plots.QuestTemplates.RewardSilver(slate.Get("points", 300f)));
            });
        if (quest is not null)
        {
            (IsChoir(power) ? component.ChoirCrisis : component.Crisis).IntelQuests.Add($"{quest.id}|{def.label}");
        }

        return quest;
    }

    /// <summary>
    /// Daily: an intel quest that has ended (playtest 2026-12-05: "I do want these to count"). A won one counts as a job
    /// won against the site's power, as the sabotage job does: once the War in Heaven is on, the front moves for the
    /// colony (if it has a side); before, a win in that power's plot, toward its reckoning, with its history and the
    /// news. A failed or ignored one counts nothing: the colony didn't choose the job.
    /// </summary>
    public static void FollowQuests(RimChroniclesGameComponent component)
    {
        var today = GenDate.DaysPassed;
        foreach (var power in new[] { Power.Empire, Power.Choir })
        {
            var state = power == Power.Choir ? component.ChoirCrisis : component.Crisis;
            foreach (var entry in state.IntelQuests.ToList())
            {
                var parts = entry.Split('|', 2);
                var quest = int.TryParse(parts[0], out var id) ? Find.QuestManager.QuestsListForReading.FirstOrDefault(q => q.id == id) : null;
                var outcome = quest is null ? Core.Plots.QuestOutcome.Other : QuestStarter.Outcome(quest.State);
                if (outcome is null)
                {
                    continue;
                }

                state.IntelQuests.Remove(entry);
                if (outcome == Core.Plots.QuestOutcome.Success)
                {
                    Credit(component, power, parts.Length > 1 ? parts[1] : "site", today);
                }
            }
        }
    }

    private static void Credit(RimChroniclesGameComponent component, Power power, string site, int today)
    {
        var faction = Powers.PowerFactions.Of(power);
        var why = $"the colony destroyed {Find.ActiveLanguageWorker.WithIndefiniteArticle(site)} a captive gave up";
        var side = component.Allegiance.SideAmong(Powers.PowerFactions.Running);
        if (component.War.State == Core.War.WarState.Started && side != Side.Undeclared)
        {
            component.War.Front += 1;
            component.War.Note(today, $"{why}: front {component.War.Front:+0;-0;0}");
            Messages.Message($"Destroying the {site} moves the front in the colony's favour ({component.War.Front:+0;-0;0}).", MessageTypeDefOf.PositiveEvent);
            return;
        }

        if (Powers.AllegianceDriver.PlotOf(component, power) is { } plot)
        {
            PowerArc.CountJob(plot, success: true);
            plot.Note(today, why);
        }

        component.SagaOf(power).RecordAssisted(site, faction?.Name ?? "", ExpansionResult.Repelled, today, why);
        component.News.Add(new NewsEvent(today, power.NewsKind, $"{Capital(why)}, and {faction?.Name ?? "its owner"}'s war effort falters.", faction?.Name ?? ""));
        Messages.Message($"Destroying the {site} counts as a job won against {faction?.Name ?? "the enemy"}.", MessageTypeDefOf.PositiveEvent);
    }

    /// <summary>The garrison of the power's nearest known site, planned as its map will be.</summary>
    private static List<(Site Site, SiteArchetypeDef? Def)> KnownSites(string power)
    {
        var home = Find.AnyPlayerHomeMap;
        var faction = FactionOf(power);
        return Find.WorldObjects.Sites.Where(s => !s.HasMap && faction is not null && s.Faction == faction)
            .Select(s => (Site: s, Def: (SiteArchetypeDef?)SiteOffers.Usable(power).FirstOrDefault(d => s.parts.Any(p => p.def == d.sitePart))))
            .Where(x => x.Def is not null)
            .OrderBy(x => home is null ? 0 : Find.WorldGrid.ApproxDistanceInTiles(home.Tile, x.Site.Tile))
            .ToList();
    }

    private static string? Garrison(string power)
    {
        var sites = KnownSites(power);
        if (sites.Count == 0)
        {
            return null;
        }

        var (site, def) = sites[0];
        var points = site.parts.FirstOrDefault(p => p.def == def!.sitePart)?.parms.threatPoints ?? def!.budget.min;
        var plan = SiteRings.Plan(def!.ToCore(), PieceLibrary.SourcesFor(def.power), points, site.ID, out _);
        var troops = IsChoir(power) ? "mechs" : "troops";
        int Count(float pts) => Math.Max(1, (int)Math.Round(pts / 150f));
        return $"The {def.label} ({site.Label}) is a walled compound around a keep: about {Count(plan.Outer.Plan.DefenderPoints)} {troops} hold the compound, "
            + $"with {plan.Gates} gate{(plan.Gates == 1 ? "" : "s")} on its {plan.Entry.ToString().ToLowerInvariant()} side, and about {Count(plan.Keep.Plan.DefenderPoints)} "
            + $"the keep, which comes out once you're inside.{(plan.Shielded ? " A shield piece in the compound shields the objective until it's destroyed." : "")}";
    }

    /// <summary>How text names a captive's rank: "an Imperial adept", "a Choir cantor".</summary>
    public static string Who(string? power, CaptiveRank rank) =>
        !IsChoir(power) ? $"an Imperial {Rank(rank)}" : rank == CaptiveRank.Officer ? "the Choir's First Voice" : $"a Choir {ChoirRank(rank)}";

    public static string ChoirRank(CaptiveRank rank) => rank switch
    {
        CaptiveRank.Herald => "cantor",
        CaptiveRank.Psyker => "choirmaster",
        CaptiveRank.Officer => "voice",
        _ => "chorister",
    };

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    public static string Rank(CaptiveRank rank) => rank switch
    {
        CaptiveRank.Soldier => "praetorian",
        CaptiveRank.Breacher => "breacher",
        CaptiveRank.Herald => "herald",
        CaptiveRank.Psyker => "adept",
        CaptiveRank.Officer => "officer",
        _ => "trooper",
    };

    // ---- Dev Mode (crisis spec §9: "RC: Spawn captive", "RC: Grant intel")

    /// <summary>Spawns a crisis unit of a chosen kind at the click as the colony's prisoner.</summary>
    [DebugAction("Rim Chronicles", "Crisis: spawn captive", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    public static List<DebugActionNode> SpawnCaptive() => UnitKit.Kinds.Select(kind => new DebugActionNode(kind.label ?? kind.defName,
        DebugActionType.ToolMap, () =>
        {
            if (EmpireDriver.EmpireFaction is not { } empire || Find.CurrentMap is not { } map || !UI.MouseCell().InBounds(map))
            {
                return;
            }

            var pawn = UnitKit.Generate(kind, empire, CrisisStage.War);
            GenSpawn.Spawn(pawn, UI.MouseCell(), map);
            pawn.guest.CapturedBy(Faction.OfPlayer);
        })).ToList();

    /// <summary>Applies a chosen intel item as if a captive had given it up.</summary>
    [DebugAction("Rim Chronicles", "Crisis: grant intel", allowedGameStates = AllowedGameStates.Playing)]
    public static List<DebugActionNode> GrantIntel() => DefDatabase<IntelDef>.AllDefsListForReading.Select(def =>
        new DebugActionNode(def.label ?? def.defName, DebugActionType.Action, () => Learn(def.ToCore(), "Granted from Dev Mode."))).ToList();
}
