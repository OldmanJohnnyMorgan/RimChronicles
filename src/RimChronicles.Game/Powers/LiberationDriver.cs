using LudeonTK;
using RimChronicles.Core.Plots;
using RimChronicles.Core.Powers;
using RimChronicles.Core.War;
using RimChronicles.Game.Engine;
using RimChronicles.Game.Quests;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace RimChronicles.Game.Powers;

/// <summary>
/// The day after a power takes or razes a town, the colony hears of it in a letter: from its ally, or (independent or
/// undeclared) from a friendly or neutral faction. A town the colony's side lost to the rival, or, for an independent
/// colony, one a power took from another faction, is offered back as a liberation quest the same day, at most
/// <see cref="Liberations.MaxOpen"/> at a time and only within <see cref="Liberations.MaxTiles"/> tiles. A freed town
/// goes back to the faction it was taken from (<see cref="Crisis.Sites.Liberation"/>). An accepted quest counts: a job
/// for the power plots before the War in Heaven, the front during it. Main thread only.
/// </summary>
public static class LiberationDriver
{
    public static void Daily(RimChroniclesGameComponent component) => Run(component, GenDate.DaysPassed - 1);

    /// <summary>Tells the conquests up to <paramref name="throughDay"/>, follows the open quests, and offers the next ones.</summary>
    private static void Run(RimChroniclesGameComponent component, int throughDay)
    {
        var book = component.Liberations;
        if (book.NoticedThroughDay < 0)
        {
            book.NoticedThroughDay = throughDay; // a new feature on an old save: start from now, don't replay the history
        }

        var running = PowerFactions.Running;
        var side = component.Allegiance.SideAmong(running);
        if (throughDay > book.NoticedThroughDay)
        {
            Notice(component, running, side, book.NoticedThroughDay + 1, throughDay);
            book.NoticedThroughDay = throughDay;
        }

        Follow(component, side);
        Offer(component, side);
        book.Prune();
    }

    /// <summary>The power factions by name, for the eligibility rule.</summary>
    private static Dictionary<Power, string> PowerNames(IReadOnlyList<Power> running) =>
        running.Select(p => (Power: p, Faction: PowerFactions.Of(p))).Where(x => x.Faction is not null).ToDictionary(x => x.Power, x => x.Faction!.Name);

    private static void Notice(RimChroniclesGameComponent component, IReadOnlyList<Power> running, string side, int fromDay, int throughDay)
    {
        var events = running
            .SelectMany(p => component.SagaOf(p).Expansions
                .Where(e => e.Day >= fromDay && e.Day <= throughDay && e.Result != ExpansionResult.Repelled)
                .Select(e => (Power: p, Record: e)))
            .OrderBy(x => x.Record.Day)
            .ToList();
        if (events.Count == 0)
        {
            return;
        }

        var names = PowerNames(running);
        var queued = new List<string>();
        foreach (var (power, record) in events.Where(x => x.Record.Result == ExpansionResult.Conquered))
        {
            var former = StoryLetters.FactionNamed(record.Faction);
            if (Liberations.Eligible(side, power, record.Faction, names, former?.HostileTo(Faction.OfPlayer) ?? true)
                && component.Liberations.Queue(record.Day, record.Settlement, power, record.Faction))
            {
                queued.Add(record.Settlement);
            }
        }

        var lines = events.Select(x =>
        {
            var holder = names.TryGetValue(x.Power, out var n) ? n : x.Power.DisplayName;
            return x.Record.Result == ExpansionResult.Conquered
                ? $"- {holder} took {x.Record.Settlement} from {x.Record.Faction}."
                : $"- {holder} razed {x.Record.Settlement}, a settlement of {x.Record.Faction}.";
        });
        var ally = Power.All.FirstOrDefault(p => p.Id == side) is { } allyPower ? PowerFactions.Of(allyPower) : null;
        var sender = ally ?? Sender(events.Select(x => x.Record.Faction), names);
        var allyLost = ally is not null && events.Any(x => x.Record.Faction == ally.Name);
        var opening = sender is null ? "Word of the fighting reaches the colony:" : $"A rider from {sender.Name} brings word of the fighting:";
        var closing = queued.Count == 0 ? ""
            : ally is not null
                ? $"\n\n{ally.Name} asks the colony to help take back what it lost. Break a garrison and its town is {ally.Name}'s again: quests to free the towns near the colony are offered, {Liberations.MaxOpen} at a time."
                : $"\n\nTheir people ask for help. Break a garrison and its town goes back to its people: quests to free the towns near the colony are offered, {Liberations.MaxOpen} at a time.";
        var label = sender is null ? "Towns fall" : $"News from {sender.Name}";
        StoryLetters.Send(label, $"{opening}\n\n{string.Join("\n", lines)}{closing}",
            allyLost ? LetterDefOf.NegativeEvent : LetterDefOf.NeutralEvent, null, sender);
    }

    /// <summary>A friendly or neutral faction to carry the news when the colony has no ally: one of the losers if it
    /// isn't hostile, else the one that likes the colony best. Null if there is none.</summary>
    private static Faction? Sender(IEnumerable<string> losers, Dictionary<Power, string> powerNames)
    {
        var candidates = Find.FactionManager.AllFactionsVisible
            .Where(f => !f.IsPlayer && !f.defeated && !f.Hidden && f.def.humanlikeFaction && !f.HostileTo(Faction.OfPlayer)
                        && !powerNames.Values.Contains(f.Name))
            .ToList();
        var lost = losers.ToHashSet();
        return candidates.Where(f => lost.Contains(f.Name)).OrderByDescending(f => f.PlayerGoodwill).FirstOrDefault()
            ?? candidates.OrderByDescending(f => f.PlayerGoodwill).FirstOrDefault();
    }

    /// <summary>An offered quest that has ended counts: success or an accepted failure. One never accepted counts nothing.</summary>
    private static void Follow(RimChroniclesGameComponent component, string side)
    {
        var today = GenDate.DaysPassed;
        foreach (var entry in component.Liberations.Entries.Where(e => e.State == LiberationState.Offered).ToList())
        {
            var quest = Find.QuestManager.QuestsListForReading.FirstOrDefault(q => q.id == entry.QuestId);
            var outcome = quest is null ? QuestOutcome.Other : QuestStarter.Outcome(quest.State);
            if (outcome is null)
            {
                continue;
            }

            entry.State = outcome switch
            {
                QuestOutcome.Success => LiberationState.Success,
                QuestOutcome.Fail => LiberationState.Fail,
                _ => LiberationState.Ignored,
            };
            entry.QuestId = -1;
            if (entry.State is LiberationState.Success or LiberationState.Fail
                && Power.All.FirstOrDefault(p => p.Id == entry.Holder) is { } holder)
            {
                Credit(component, side, holder, entry, entry.State == LiberationState.Success, today);
            }
        }
    }

    private static void Credit(RimChroniclesGameComponent component, string side, Power holder, LiberationEntry entry, bool success, int today)
    {
        var what = $"liberation of {entry.Settlement} {(success ? "won" : "lost")}";
        switch (Liberations.CreditFor(side, holder, component.War.State == WarState.Started))
        {
            case { Front: true }:
                component.War.Front += success ? 1 : -1;
                component.War.Note(today, $"{what}: front {component.War.Front:+0;-0;0}");
                Messages.Message(success
                        ? $"Freeing {entry.Settlement} moves the front in the colony's favour ({component.War.Front:+0;-0;0})."
                        : $"The failed liberation of {entry.Settlement} moves the front against the colony ({component.War.Front:+0;-0;0}).",
                    success ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NegativeEvent);
                break;
            case { Plot: { } power } when AllegianceDriver.PlotOf(component, power) is { } plot:
                PowerArc.CountJob(plot, success);
                plot.Note(today, what);
                // Said aloud (playtest 2026-12-05: the result used to land silently in the plot's tally).
                var holderName = PowerFactions.Of(holder)?.Name ?? "its holder";
                var against = power == holder;
                Messages.Message(success
                        ? $"Freeing {entry.Settlement} counts as a job won {(against ? $"against {holderName}" : $"for {PowerFactions.Of(power)?.Name ?? "the colony's ally"}")}."
                        : $"The failed liberation of {entry.Settlement} counts as a job lost {(against ? $"against {holderName}" : $"for {PowerFactions.Of(power)?.Name ?? "the colony's ally"}")}.",
                    success ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NegativeEvent);
                component.News.Add(new Core.News.NewsEvent(today, holder.NewsKind, success
                    ? $"{entry.Settlement} was freed from {holderName} by the colony, and goes back to {entry.Former}."
                    : $"The colony's attempt to free {entry.Settlement} from {holderName} failed.", holderName));
                break;
        }
    }

    /// <summary>Offers queued towns while slots are free. A town that has changed hands, is out of reach or has lost
    /// its owner lapses.</summary>
    private static void Offer(RimChroniclesGameComponent component, string side)
    {
        var book = component.Liberations;
        foreach (var entry in book.Waiting)
        {
            if (book.OpenQuests >= Liberations.MaxOpen)
            {
                return;
            }

            if (side == Side.Undeclared || Power.All.FirstOrDefault(p => p.Id == entry.Holder) is not { } holder
                || PowerFactions.Of(holder) is not { } holderFaction || StoryLetters.FactionNamed(entry.Former) is not { defeated: false } former
                || (side == Side.Independent && former.HostileTo(Faction.OfPlayer))
                || Town(entry.Settlement, holderFaction) is not { } town
                || Crisis.Sites.SiteOffers.Usable(holder.Id).FirstOrDefault(d => d.needsHolding) is not { } archetype)
            {
                entry.State = LiberationState.Lapsed;
                continue;
            }

            var garrison = holder == Power.Choir ? "a Chorus garrison" : "an Imperial garrison";
            var quest = QuestOffers.Liberation(archetype, holderFaction, town, former, $"Free {town.Label}",
                $"{holderFaction.Name} took {town.Label} from {former.Name} on day {entry.Day}, and {garrison} holds it near {Faction.OfPlayer.Name}. "
                + $"Destroy the comms console in the garrison's keep, behind its shield, and {town.Label} goes back to {former.Name}."
                + (component.War.State == WarState.Started ? "\n\nFreeing it moves the War in Heaven's front for the colony; failing once accepted moves it against."
                    : "\n\nFreeing it counts as a job won for the colony's side; failing once accepted counts as one lost."));
            if (quest is null)
            {
                entry.State = LiberationState.Lapsed;
                continue;
            }

            entry.State = LiberationState.Offered;
            entry.QuestId = quest.id;
        }
    }

    /// <summary>The town if <paramref name="holder"/> still holds it, near enough, with no map open and no quest on it.</summary>
    private static Settlement? Town(string label, Faction holder)
    {
        if (Find.AnyPlayerHomeMap?.Tile is not { } home)
        {
            return null;
        }

        var questTargets = Find.QuestManager.QuestsListForReading
            .Where(q => q.State is QuestState.Ongoing or QuestState.NotYetAccepted)
            .SelectMany(q => q.QuestLookTargets).Where(t => t.HasWorldObject).Select(t => t.WorldObject).ToHashSet();
        return Find.WorldObjects.Settlements.FirstOrDefault(s => s.Label == label && s.Faction == holder && !s.HasMap
            && !questTargets.Contains(s) && s.Tile.Layer == home.Layer && Find.WorldGrid.ApproxDistanceInTiles(home, s.Tile) <= Liberations.MaxTiles);
    }

    [DebugAction("Rim Chronicles", "Liberations: tell and offer now", allowedGameStates = AllowedGameStates.Playing)]
    public static void DevNow()
    {
        if (RimChroniclesGameComponent.Current is { } component)
        {
            Run(component, GenDate.DaysPassed); // today's conquests too
        }
    }

    [DebugAction("Rim Chronicles", "Liberations: show", allowedGameStates = AllowedGameStates.Playing)]
    public static void DevShow()
    {
        if (RimChroniclesGameComponent.Current is not { } component)
        {
            return;
        }

        var book = component.Liberations;
        var side = component.Allegiance.SideAmong(PowerFactions.Running);
        var lines = new List<string>
        {
            $"Side: {(side.Length == 0 ? "undeclared (letters only, no quests)" : side)}. War: {component.War.State}, front {component.War.Front:+0;-0;0}.",
            $"Conquests told through day {book.NoticedThroughDay}. Open quests: {book.OpenQuests} of {Liberations.MaxOpen}.",
            "",
        };
        lines.AddRange(book.Entries.Select(e => $"  day {e.Day}: {e.Settlement} (held by {e.Holder}, taken from {e.Former}): {e.State}"
            + (e.QuestId >= 0 ? $", quest {e.QuestId}" : "")));
        if (book.Entries.Count == 0)
        {
            lines.Add("  no liberations yet");
        }

        Find.WindowStack.Add(new Dialog_MessageBox(string.Join("\n", lines)));
    }
}
