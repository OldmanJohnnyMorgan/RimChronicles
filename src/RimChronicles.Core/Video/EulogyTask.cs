using RimChronicles.Core.Snapshots;
using RimChronicles.Core.Summaries;
using RimChronicles.Llm;
using RimChronicles.Llm.Chat;
using RimChronicles.Llm.Prompts;
using RimChronicles.Llm.Tasks;
using RimChronicles.Llm.Validation;

namespace RimChronicles.Core.Video;

/// <summary>
/// The eulogy task (video plan V3): the fall's epilogue, written when the colony falls, built the same way for the game
/// and the harness. A eulogy rather than a victory: what took the colony, who mattered, what's left. A separate task
/// from the epilogue, so the victories' tested prompt (epilogue v3) doesn't change. The template eulogy is the fallback.
/// </summary>
public static class EulogyTask
{
    public const string TaskName = "eulogy";

    /// <summary>Allowed length in words. The prompt asks for 60 to 140.</summary>
    public static readonly (int Min, int Max) WordRange = (45, 200);

    /// <summary>The people the eulogy must name: the first three.</summary>
    public static IReadOnlyList<string> Required(EulogyCase c) => c.People.Take(3).Select(p => p.Name).ToList();

    /// <summary>What happened, in one or two plain sentences, for the prompt and the template.</summary>
    public static string Meaning(EulogyCase c, string colony)
    {
        var enemy = c.Enemy is { Length: > 0 } e ? e : null;
        return EndingText.UpperFirst(c.Card switch
        {
            VideoEndings.FallenEmpire => $"{enemy ?? "The Empire"} took {colony}. No one was left to hold the gate.",
            VideoEndings.FallenChoir when c.Converted => $"The last of {colony}'s people went over to {enemy ?? "the Hollow Choir"}. No one was left in the colony.",
            VideoEndings.FallenChoir => $"The mechs of {enemy ?? "the Hollow Choir"} overran {colony}. No one was left.",
            VideoEndings.FallenNemesis => $"{c.Nemesis ?? "The colony's nemesis"}, the raider {colony} had feared for so long, killed the last of its people.",
            VideoEndings.FallenRaid => enemy is null ? $"Raiders overran {colony}. No one was left." : $"Raiders of {enemy} overran {colony}. No one was left.",
            VideoEndings.FallenCaptured => $"{enemy ?? "Raiders"} carried off the last of {colony}'s people. No one was left in the colony.",
            _ => c.Cause switch
            {
                "hunger" => $"Hunger took the last of {colony}'s people.",
                "cold" => $"The cold took the last of {colony}'s people.",
                "heat" => $"The heat took the last of {colony}'s people.",
                "disease" => $"Sickness took the last of {colony}'s people.",
                "animals" => $"Wild animals killed the last of {colony}'s people.",
                "mental" => $"The last of {colony}'s people walked away, and no one came back.",
                "accident" => $"An accident took the last of {colony}'s people.",
                _ => $"The rim took the last of {colony}'s people.",
            },
        });
    }

    public static string Template(EulogyCase c, string colony)
    {
        var people = c.People.Take(4).Select(p => $"{p.Name}, who {p.Deed}").ToList();
        var middle = people.Count == 0
            ? $"Many hands built {colony}. None of them are left to tell it."
            : $"It should be told of {string.Join("; of ", people)}.";
        var close = c.Card switch
        {
            VideoEndings.FallenEmpire => "Imperial banners hang over the gate now. The fields have already gone to weeds.",
            VideoEndings.FallenChoir => "At night the hills hum where the colony's lights used to be.",
            VideoEndings.FallenNemesis => "The gate stands open. No one is left to close it.",
            VideoEndings.FallenRaid => "The smoke has cleared. The walls still stand, with no one behind them.",
            VideoEndings.FallenCaptured => "The beds are still made. The tracks lead away from the gate and don't come back.",
            _ => "Snow settles on the roofs. No one lights the lamps anymore.",
        };
        return $"{Meaning(c, colony)}\n\n{middle}\n\n{close}";
    }

    public static IReadOnlyList<IOutputCheck> Checks(EulogyCase c, TaskPromptInput input) =>
    [
        new WordCountCheck(WordRange.Min, WordRange.Max), new GroundingCheck(input.AllowedNames), new BannedPhraseCheck(),
        new RequiredTextCheck(Required(c), "every one of the first three colonists by name"),
    ];

    public static (TaskDefinition<string> Definition, TaskPromptInput Input) Build(
        PromptLibrary library, EulogyCase c, string colony, ModelTier tier, ThinkingMode thinking, IFallback<string> fallback)
    {
        var input = WorldSummarizer.ForEulogy(c, colony);
        return (new TaskDefinition<string>
        {
            Prompt = library.Get(TaskName),
            Variables = input.Variables,
            Checks = Checks(c, input),
            Parse = text => text.Trim(),
            Fallback = fallback,
            Tier = tier,
            UseGrammar = false,
            Thinking = thinking,
        }, input);
    }
}
