using LudeonTK;
using RimChronicles.Core.Empire;
using RimChronicles.Core.Powers;
using RimChronicles.Core.News;
using RimChronicles.Core.Plots;
using RimChronicles.Game.Plots;
using RimChronicles.Game.Quests;
using RimChronicles.Game.Engine;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace RimChronicles.Game.Empire;

/// <summary>The Empire's acts in game (Stage 5 M4), as a plot the director runs: the Act 1 envoy and the colony's
/// stance, Act 2 jobs that fit the stance (quests built from the templates) and their aftermath on the world map, and
/// the Act 3 reckoning. Template letters only. Main thread only.</summary>
public static class EmpireBeats
{
    public static void Register() => PlotDriver.Register(Power.Empire.PlotTemplateId,
        plot => RimChroniclesGameComponent.Current is { } c ? PowerArc.Transitions(plot, c.Empire, GenDate.DaysPassed) : [], Fire,
        subOptions: SiteOptions);

    /// <summary>The Imperial sites a sabotage job may target (crisis C11, tech spec R7), for the director's second call.
    /// Empty unless the director may decide the crisis: otherwise the site is picked by weight.</summary>
    public static IReadOnlyList<PlotTransition> SiteOptions(Plot plot, PlotTransition option) =>
        option.Step == PowerStep.SabotageImperial && Crisis.CrisisDriver.DirectorDecides
            && RimChroniclesGameComponent.Current is { } component && EmpireDriver.EmpireFaction is { } empire
            ? Crisis.Sites.SiteOffers.Allowed(component, empire).Select(a => new PlotTransition(a.Id, a.Name, a.Weight, a.Desc)).ToList()
            : [];

    private static string Colony => Faction.OfPlayer.Name;

    /// <summary>Starts the Empire plot once the Empire is awake, if it hasn't one yet. The envoy comes a few days later.</summary>
    public static void EnsurePlot(RimChroniclesGameComponent component, int today)
    {
        var book = component.Plots;
        if (book.Active.Concat(book.Finished).Any(p => p.Template == Power.Empire.PlotTemplateId)
            || PlotTemplateDef.Find(Power.Empire.PlotTemplateId) is not { } template)
        {
            return;
        }

        book.Start(template, new ProtagonistSlot { Kind = ProtagonistKind.Colony, PawnId = Inheritance.ColonyId, Name = Colony },
            today, Rand.RangeInclusive(2, 5), "the Empire is stirring");
    }

    public static Plot? Current(RimChroniclesGameComponent component) =>
        component.Plots.Active.FirstOrDefault(p => p.Template == Power.Empire.PlotTemplateId);

    public static bool Fire(RimChroniclesGameComponent component, Plot plot, PlotTemplate template, int today, PlotTransition transition)
    {
        if (EmpireDriver.EmpireFaction is not { } empire)
        {
            return false;
        }

        var gap = PlotGaps.Roll(template);
        switch (transition.Step)
        {
            case PowerStep.Envoy:
            {
                var (label, text) = EmpireLetters.Envoy(empire.Name, Colony);
                var offer = Powers.EnvoyChoices.For(component, Power.Empire, text, Colony,
                [
                    new PlotChoice("Stand with the Empire", PowerStance.Ally),
                    new PlotChoice("Stand against it", PowerStance.Oppose),
                    new PlotChoice("Keep out of it", PowerStance.Neutral),
                ], "the colony keeps out of it");
                ChoiceLetter_Plot.Send(plot, PowerArc.Stance, label, offer.Text, offer.Choices, PowerArc.EnvoyTimeoutDays, offer.IfUnanswered, empire);
                component.Plots.Advance(plot, PlotBeat.Hook, today, PowerArc.EnvoyTimeoutDays + 1, "Act 1: the envoy asks the colony's stance");
                return true;
            }

            case PowerStep.Expansion:
            {
                var stance = PowerArc.StanceOf(plot);
                plot.SetFact(PowerArc.Stance, stance);
                ApplyStance(empire, stance);
                Send(plot, EmpireLetters.Marches(stance, empire.Name, Colony), stance == PowerStance.Oppose ? LetterDefOf.ThreatBig : LetterDefOf.NeutralEvent);
                component.Plots.Advance(plot, PlotBeat.Complication, today, gap, $"Act 2: the Empire marches; the colony is {stance}");
                return true;
            }

            case PowerStep.EscortEnvoy:
            {
                if (empire.HostileTo(Faction.OfPlayer) || QuestOffers.NearestSettlement(s => s.Faction == empire) is not { } destination)
                {
                    return false;
                }

                return StartQuest(component, plot, today, transition.Step, destination.Label, () => QuestOffers.Escort(component, plot, empire, destination,
                    Rand.RangeInclusive(1, 2), $"Escort Imperial envoys to {destination.Label}",
                    $"{empire.Name} asks its ally {Colony} to see its envoys safely to {destination.Label}. Take them there by caravan within "
                    + $"{QuestTemplates.EscortDays} days."));
            }

            case PowerStep.ConquestJob:
            {
                if (NextImperialTarget(empire, friendlyToPlayer: null) is not { } target)
                {
                    return false;
                }

                return StartQuest(component, plot, today, transition.Step, target.Label, () => QuestOffers.Sabotage(component, plot, target, null,
                    $"Weaken {target.Label}",
                    $"{empire.Name} means to take {target.Label}, held by {target.Faction.Name}, and asks its ally {Colony} to destroy the comms "
                    + $"console there first. Do it within {QuestTemplates.SabotageDays} days, and {target.Label} will fall to the Empire."));
            }

            case PowerStep.DefendAlly:
            {
                if (!empire.HostileTo(Faction.OfPlayer) || NextImperialTarget(empire, friendlyToPlayer: true) is not { } ally)
                {
                    return false;
                }

                return StartQuest(component, plot, today, transition.Step, ally.Label, () => QuestOffers.DefendAlly(component, plot, ally, empire,
                    $"Break the siege of {ally.Label}",
                    $"An Imperial column has camped outside {ally.Label}, held by {ally.Faction.Name}. Clear the camp, or {ally.Label} will fall to the Empire."));
            }

            case PowerStep.SabotageImperial:
            {
                if (!empire.HostileTo(Faction.OfPlayer))
                {
                    return false;
                }

                // While the crisis runs, the sabotage is an Imperial site (C9); otherwise, or with no site defs, a settlement.
                if (Crisis.Sites.SiteOffers.Pick(component, empire, transition.Sub) is { } archetype)
                {
                    if (archetype.needsHolding)
                    {
                        if (Crisis.Sites.SiteOffers.Holding(component, empire) is not { } held)
                        {
                            return false; // the holding changed hands since the options were read; it decides again later
                        }

                        var town = held.Settlement.Label;
                        return StartQuest(component, plot, today, transition.Step, town, () => QuestOffers.ImperialSite(component, plot, archetype, empire,
                            $"Liberate {town}",
                            $"{empire.Name} took {town} from {held.Former.Name}, and an Imperial garrison holds it near {Colony}. Destroy the comms "
                            + $"console in the garrison's keep, behind its shield, and {town} goes back to {held.Former.Name}.", held));
                    }

                    var near = QuestOffers.NearestSettlement(s => s.Faction == empire)?.Label ?? archetype.label;
                    return StartQuest(component, plot, today, transition.Step, near, () => QuestOffers.ImperialSite(component, plot, archetype, empire,
                        $"Destroy the {archetype.label}",
                        $"{empire.Name} has raised {Find.ActiveLanguageWorker.WithIndefiniteArticle(archetype.label)} near {Colony}: "
                        + $"{archetype.description}. Destroy its objective before the site is abandoned, and the Empire's advance will falter."));
                }

                if (QuestOffers.NearestSettlement(s => s.Faction == empire) is not { } target)
                {
                    return false;
                }

                return StartQuest(component, plot, today, transition.Step, target.Label, () => QuestOffers.Sabotage(component, plot, target, null,
                    $"Sabotage {target.Label}",
                    $"Destroy the comms console in the Imperial settlement of {target.Label} within {QuestTemplates.SabotageDays} days, "
                    + "and the Empire's advance will falter."));
            }

            case PowerStep.Tribute:
            {
                var silver = TributeSilver(WealthUtility.PlayerWealth);
                PowerArc.StartJob(plot, PowerStep.Tribute, "", today);
                var (label, text) = EmpireLetters.TributeDemand(empire.Name, Colony, silver);
                ChoiceLetter_Plot.Send(plot, PowerArc.Answer, label, text,
                [
                    new PlotChoice($"Pay {silver} silver", PowerArc.TributePaid, Silver: silver),
                    new PlotChoice("Refuse", PowerArc.TributeRefused),
                    new PlotChoice("Swear fealty", PowerArc.TributeFealty),
                ], PowerArc.LetterTimeoutDays, "the tribute goes unpaid, though the Empire doesn't go to war over it", empire);
                component.Plots.Advance(plot, plot.Beat, today, PlotBook.JobCheckDays, "the Empire demands tribute");
                return true;
            }

            case PowerStep.Aftermath:
                Aftermath(component, plot, empire, today);
                component.Plots.Advance(plot, plot.Beat, today, plot.Fact(PowerArc.EndingFact) is { Length: > 0 } ? 1 : gap, "the job's aftermath");
                return true;

            case PowerStep.Reckoning:
            {
                var ascendant = PowerArc.ReckoningScore(plot, component.Empire) > 0;
                component.Empire.Reckon(ascendant, today);
                Send(plot, EmpireLetters.Reckoning(ascendant, empire.Name, Colony), LetterDefOf.ThreatBig);
                component.News.Add(new NewsEvent(today, Power.Empire.NewsKind,
                    ascendant ? $"{empire.Name} issued final demands to every settlement on the rim" : $"{empire.Name} pulled back its columns after heavy losses",
                    empire.Name));
                component.Plots.Advance(plot, PlotBeat.Choice, today, gap, ascendant ? "Act 3: the Empire is ascendant" : "Act 3: the Empire is breaking");
                return true;
            }

            case PowerStep.Governorship:
            {
                var holder = component.Empire.HighTitleHolder;
                if (holder.Length == 0)
                {
                    return false;
                }

                PowerArc.StartJob(plot, transition.Step, holder, today);
                var (label, text) = EmpireLetters.Governorship(empire.Name, Colony, holder);
                ChoiceLetter_Plot.Send(plot, PowerArc.Answer, label, text,
                    [new PlotChoice("Accept the governorship", PowerArc.Accept), new PlotChoice("Not yet", PowerArc.Decline)], PowerArc.LetterTimeoutDays,
                    "it counts as not yet", empire);
                component.Plots.Advance(plot, PlotBeat.Choice, today, PlotBook.JobCheckDays, "Act 3: the Empire offers a governorship");
                return true;
            }

            case PowerStep.FinalDemand:
            case PowerStep.Treaty:
            {
                PowerArc.StartJob(plot, transition.Step, "", today);
                var final = transition.Step == PowerStep.FinalDemand;
                var (label, text) = final ? EmpireLetters.FinalDemand(empire.Name, Colony) : EmpireLetters.Treaty(empire.Name, Colony);
                ChoiceLetter_Plot.Send(plot, PowerArc.Answer, label, text, final
                    ? [new PlotChoice("Submit to the Empire", PowerArc.Accept), new PlotChoice("Refuse", PowerArc.Decline)]
                    : [new PlotChoice("Sign the treaty", PowerArc.Accept), new PlotChoice("Fight on", PowerArc.Decline)],
                    PowerArc.LetterTimeoutDays, final ? "it counts as a refusal: war" : "no treaty is signed", empire);
                component.Plots.Advance(plot, PlotBeat.Choice, today, PlotBook.JobCheckDays, final ? "Act 3: the final demand" : "Act 3: a treaty is offered");
                return true;
            }

            case PowerStep.StormCapital:
            {
                if (!empire.HostileTo(Faction.OfPlayer) || Capital(empire) is not { } capital)
                {
                    return false;
                }

                var allies = string.Join(" and ", Find.FactionManager.AllFactionsVisible
                    .Where(f => f != empire && !f.IsPlayer && !f.defeated && f.RelationKindWith(Faction.OfPlayer) == FactionRelationKind.Ally)
                    .Select(f => f.Name).Take(3));
                var (name, description) = EmpireLetters.CapitalQuest(empire.Name, capital.Label, allies);
                PowerArc.StartJob(plot, transition.Step, capital.Label, today);
                if (QuestOffers.Capital(component, plot, capital, name, description) is null)
                {
                    plot.SetFact(PowerArc.Job, "");
                    return false;
                }

                component.Plots.Advance(plot, PlotBeat.Choice, today, PlotBook.JobCheckDays, $"Act 3: storm {capital.Label}");
                return true;
            }

            case PowerStep.Ending:
                if (plot.Fact(PowerArc.EndingFact) == Power.Empire.DefeatEnding && War.WarDriver.CapitalFallDestroys(component))
                {
                    War.WarDriver.Destroy(component, Power.Empire, today, $"its capital fell to {Colony}"); // R11: not the Resistance ending
                    return true;
                }

                EmpireEndings.Finish(component, plot, plot.Fact(PowerArc.EndingFact) ?? EmpireEnding.Independence, empire, today);
                return true;

            default:
                return false;
        }
    }

    /// <summary>The Imperial capital: the Empire's oldest settlement (lowest id), with no map open.</summary>
    public static Settlement? Capital(Faction empire) =>
        Find.WorldObjects.Settlements.Where(s => s.Faction == empire && !s.HasMap).OrderBy(s => s.ID).FirstOrDefault();

    /// <summary>Tribute: 1% of colony wealth, rounded to 50, between 200 and 2,000 silver.</summary>
    public static int TributeSilver(float wealth) => (int)Math.Clamp(Math.Round(wealth * 0.01f / 50f) * 50f, 200f, 2000f);

    private static bool StartQuest(RimChroniclesGameComponent component, Plot plot, int today, string step, string target, Func<Quest?> offer)
    {
        PowerArc.StartJob(plot, step, target, today);
        if (offer() is null)
        {
            plot.SetFact(PowerArc.Job, "");
            return false;
        }

        component.Plots.Advance(plot, plot.Beat, today, PlotBook.JobCheckDays, $"job: {step} at {target}");
        return true;
    }

    /// <summary>The settlement the Empire would most likely attack next (nearest to an Imperial one), optionally only
    /// those of factions friendly (or not) to the colony.</summary>
    private static Settlement? NextImperialTarget(Faction empire, bool? friendlyToPlayer) =>
        EmpireDriver.Targets(empire)
            .Where(t => friendlyToPlayer is not { } friendly || t.Value.Faction.HostileTo(Faction.OfPlayer) != friendly)
            .OrderBy(t => t.Key.Distance)
            .Select(t => t.Value)
            .FirstOrDefault();

    /// <summary>Ally: goodwill up to at least +25. Oppose: war (goodwill down to -100). Neutral: no change.</summary>
    private static void ApplyStance(Faction empire, string stance) => Powers.PowerFactions.ApplyStance(empire, stance);

    /// <summary>Applies a finished job to the world: settlements change hands, goodwill moves, the stance may change.</summary>
    private static void Aftermath(RimChroniclesGameComponent component, Plot plot, Faction empire, int today)
    {
        var r = PowerArc.FinishJob(plot);
        var settlement = Find.WorldObjects.Settlements.FirstOrDefault(s => s.Label == r.Target);
        switch (r.Job, r.Success)
        {
            case (PowerStep.EscortEnvoy, var ok):
                empire.TryAffectGoodwillWith(Faction.OfPlayer, ok ? 12 : -8, canSendMessage: true, canSendHostilityLetter: true);
                if (ok)
                {
                    GrantFavor(empire);
                }

                break;
            case (PowerStep.ConquestJob, true):
                if (settlement is { HasMap: false } && settlement.Faction != empire && !settlement.Faction.IsPlayer)
                {
                    EmpireDriver.Conquer(component, settlement, empire, today, $"{r.Target} fell after the colony's sabotage", news: false);
                }

                GrantFavor(empire);
                break;
            case (PowerStep.DefendAlly, true):
                component.Empire.RecordAssisted(r.Target, settlement?.Faction.Name ?? "", ExpansionResult.Repelled, today, $"the colony broke the siege of {r.Target}");
                settlement?.Faction.TryAffectGoodwillWith(Faction.OfPlayer, 10, canSendMessage: true, canSendHostilityLetter: false);
                break;
            case (PowerStep.DefendAlly, false):
                if (settlement is { HasMap: false } && settlement.Faction != empire && !settlement.Faction.IsPlayer)
                {
                    EmpireDriver.Conquer(component, settlement, empire, today, $"{r.Target} fell after the siege", news: false);
                }

                break;
            case (PowerStep.SabotageImperial, true):
                component.Empire.RecordAssisted(r.Target, empire.Name, ExpansionResult.Repelled, today, $"the colony sabotaged {r.Target}");
                break;
            case (PowerStep.Tribute or PowerStep.FinalDemand or PowerStep.Treaty, _):
                if (r.NewStance is { } stance)
                {
                    ApplyStance(empire, stance);
                    Send(plot, EmpireLetters.StanceTaken(stance, empire.Name, Colony), stance == PowerStance.Oppose ? LetterDefOf.ThreatBig : LetterDefOf.NeutralEvent);
                }
                else if (r.Job == PowerStep.Tribute && !r.Success)
                {
                    empire.TryAffectGoodwillWith(Faction.OfPlayer, -10, canSendMessage: true, canSendHostilityLetter: true); // ignored
                }

                break;
        }

        if (EmpireLetters.AftermathNews(r, empire.Name, Colony) is { Length: > 0 } news)
        {
            component.News.Add(new NewsEvent(today, Power.Empire.NewsKind, news, empire.Name));
        }

        if (Prefs.DevMode)
        {
            Log.Message($"[Rim Chronicles] Empire job {r.Job} at {r.Target}: {(r.Success ? "success" : "failure")}{(r.NewStance is { } s ? $"; stance now {s}" : "")}.");
        }
    }

    /// <summary>Royal favor for an ally's service: 4 favor to the colonist who already has the most with the Empire
    /// (so service builds toward a title), then the title is updated as vanilla does after a favor reward.</summary>
    public const int FavorPerJob = 4;

    private static void GrantFavor(Faction empire)
    {
        if (!ModsConfig.RoyaltyActive || PawnsFinder.AllMaps_FreeColonists.Where(p => p.royalty is not null)
                .OrderByDescending(p => p.royalty.GetFavor(empire)).ThenBy(p => p.ThingID, StringComparer.Ordinal).FirstOrDefault() is not { } pawn)
        {
            return;
        }

        pawn.royalty.GainFavor(empire, FavorPerJob);
        pawn.royalty.TryUpdateTitle(empire);
    }

    /// <summary>The colonist with the highest Imperial title at Knight or above, or "".</summary>
    public static string HighTitleHolder(Faction empire) =>
        RoyalTitleDefOf.Knight is not { } knight ? "" :
        PawnsFinder.AllMaps_FreeColonists
            .Select(p => (Pawn: p, Title: p.royalty?.GetCurrentTitle(empire)))
            .Where(x => x.Title is not null && x.Title.seniority >= knight.seniority)
            .OrderByDescending(x => x.Title!.seniority).ThenBy(x => x.Pawn.ThingID, StringComparer.Ordinal)
            .Select(x => x.Pawn.LabelShort)
            .FirstOrDefault() ?? "";

    private static void Send(Plot plot, (string Label, string Text) letter, LetterDef def)
    {
        plot.Tell(GenDate.DaysPassed, letter.Label, letter.Text);
        StoryLetters.Send(letter.Label, letter.Text, def, faction: StoryLetters.Empire);
    }

    [DebugAction("Rim Chronicles", "Empire: set stance", allowedGameStates = AllowedGameStates.Playing)]
    public static void DevStance()
    {
        if (RimChroniclesGameComponent.Current is not { } component || Current(component) is not { } plot || EmpireDriver.EmpireFaction is not { } empire)
        {
            Messages.Message("Rim Chronicles: no Empire plot yet (Empire: trigger awakening).", MessageTypeDefOf.RejectInput, historical: false);
            return;
        }

        Find.WindowStack.Add(new FloatMenu(new[] { PowerStance.Ally, PowerStance.Oppose, PowerStance.Neutral }
            .Select(stance => new FloatMenuOption(stance, () =>
            {
                plot.SetFact(PowerArc.Stance, stance);
                plot.Note(GenDate.DaysPassed, $"stance set to {stance} (Dev Mode)");
                if (plot.Beat != PlotBeat.Hook)
                {
                    ApplyStance(empire, stance);
                }
            }))
            .ToList()));
    }
}
