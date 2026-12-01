using LudeonTK;
using RimChronicles.Core.Plots;
using RimChronicles.Core.Plots.LostFamily;
using RimChronicles.Core.Plots.Nemesis;
using RimChronicles.Core.Powers;
using RimChronicles.Core.Snapshots;
using RimChronicles.Core.Video;
using RimChronicles.Game.Engine;
using RimChronicles.Game.Plots;
using RimChronicles.Llm.Chat;
using RimWorld;
using Verse;

namespace RimChronicles.Game.Video;

/// <summary>
/// The colony's eulogy (video plan V3): when it falls, the model (or the template) writes its last words. They come as
/// a letter after vanilla's game over, and are kept in the fall's <see cref="GameEnd"/> for the video. Main thread only.
/// </summary>
public static class Eulogy
{
    private static string Colony => Faction.OfPlayer.Name;

    public static void Write(RimChroniclesGameComponent component, GameEnd end)
    {
        var c = CaseFor(component, end);
        var colony = Colony;
        var template = EulogyTask.Template(c, colony);
        var title = $"Rim Chronicles: {end.CardTitle}";
        end.Meaning = EulogyTask.Meaning(c, colony);
        EndingRecorder.WriteSealed(component, end);
        PlotNarrator.Run(component, "the eulogy", template,
            text => StoryLetters.Send(title, text, LetterDefOf.Death),
            (prompts, tier, fallback) => EulogyTask.Build(prompts, c, colony, tier, ThinkingMode.Off, fallback).Definition,
            keep: EndingRecorder.Keeper(component, end));
    }

    /// <summary>The eulogy's facts: the fall, who did it, up to four colonists who mattered (the stories' protagonists,
    /// then the last colonists, each with their fate) and the story's main events.</summary>
    public static EulogyCase CaseFor(RimChroniclesGameComponent component, GameEnd end)
    {
        var enemy = EndingRecorder.FindFaction(end.Faction)?.Name;
        var nemesis = EndingRecorder.FindPawn(end.Nemesis)?.LabelShort;
        var fates = end.Fates.ToDictionary(f => f.Pawn, f => f);
        var people = new List<EpiloguePerson>();
        var named = new HashSet<string>();

        void Add(Pawn pawn, string deed)
        {
            var id = EndingRecorder.PawnId(pawn);
            if (people.Count >= 4 || !named.Add(id))
            {
                return;
            }

            var fate = fates.TryGetValue(id, out var f) ? FatePhrase(f) : null;
            people.Add(new EpiloguePerson
            {
                Name = pawn.LabelShort,
                Pronoun = NemesisTracker.Pronoun(pawn),
                Deed = fate is null ? deed : $"{deed}, and {fate}",
                Dead = fate is null && pawn.Dead, // a fate already says how it ended
            });
        }

        foreach (var story in component.Plots.Active.Concat(component.Plots.Finished)
                     .Where(p => p.Protagonist.Kind == ProtagonistKind.Pawn).OrderBy(p => p.StartDay).Take(2))
        {
            var deed = story.Template switch
            {
                NemesisPlot.TemplateId => $"never forgot the raider {story.Fact(NemesisPlot.NemesisName) ?? "who wronged the colony"}",
                LostFamilyArc.TemplateId when story.Outcome == "reunited" => $"brought {story.Fact(LostFamilyArc.KinName) ?? "family"} home",
                LostFamilyArc.TemplateId => $"searched for {story.Fact(LostFamilyArc.KinName) ?? "lost family"}",
                _ => null,
            };
            if (deed is not null && component.TrackedOrFind(story.Protagonist.PawnId) is { } pawn)
            {
                Add(pawn, deed);
            }
        }

        foreach (var f in end.Fates.AsEnumerable().Reverse())
        {
            if (EndingRecorder.FindPawn(f.Pawn) is { } pawn)
            {
                Add(pawn, BestHand(pawn) is { } skill ? $"was the colony's best hand at {skill}" : "was one of the last of the colony");
            }
        }

        var events = new List<string>();
        foreach (var power in Power.All)
        {
            var saga = component.SagaOf(power);
            if (saga.State is PowerState.Awakened or PowerState.Ascendant or PowerState.Broken && Powers.PowerFactions.Of(power) is { } faction)
            {
                events.Add($"{faction.Name} woke.");
            }
        }

        if (component.War.StartDay >= 0)
        {
            events.Add($"The War in Heaven began on day {component.War.StartDay}.");
        }

        events.Add($"{Colony} fell on day {end.Day}.");
        return new EulogyCase
        {
            Card = end.Card, Enemy = enemy, Nemesis = nemesis, Converted = end.Converted, Cause = end.Cause.Length > 0 ? end.Cause : "unknown",
            People = people, Events = events,
        };
    }

    /// <summary>How a loss ended, as a phrase after the pawn's name ("was killed by the Iron Jackals").</summary>
    public static string? FatePhrase(FateRecord f)
    {
        var by = EndingRecorder.FindFaction(f.Faction)?.Name;
        return f.Fate switch
        {
            Core.Video.Fate.Killed when f.ByNemesis && EndingRecorder.FindPawn(f.Nemesis) is { } n => $"was killed by {n.LabelShort}",
            Core.Video.Fate.Killed when by is not null => $"was killed by {by}",
            Core.Video.Fate.Killed => "was killed",
            Core.Video.Fate.Died => f.Cause switch
            {
                RimCause.Hunger => "starved",
                RimCause.Cold => "froze",
                RimCause.Heat => "died of the heat",
                RimCause.Disease => "died of sickness",
                RimCause.Animals => "was killed by animals",
                _ => "died",
            },
            Core.Video.Fate.Captured or Core.Video.Fate.Kidnapped => by is null ? "was carried off" : $"was carried off by {by}",
            Core.Video.Fate.Converted => by is null ? "went over to the Choir" : $"went over to {by}",
            Core.Video.Fate.Left => "walked away",
            _ => null,
        };
    }

    private static string? BestHand(Pawn pawn) =>
        pawn.skills?.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).FirstOrDefault()?.def.label;

    [DebugAction("Rim Chronicles", "Video: write the eulogy again", allowedGameStates = AllowedGameStates.Playing)]
    public static void DevWrite()
    {
        if (RimChroniclesGameComponent.Current is not { } component || component.Endings.Sealed is not { } end || !component.Endings.Fell)
        {
            Messages.Message("Rim Chronicles: the colony hasn't fallen in this book (Video: make the colony fall).", MessageTypeDefOf.RejectInput, historical: false);
            return;
        }

        Write(component, end);
    }
}
