using RimChronicles.Core.Snapshots;
using RimChronicles.Core.Summaries;
using RimChronicles.Core.Video;
using RimChronicles.Llm.Prompts;
using RimChronicles.Llm.Validation;
using RimChronicles.Tests.TestSupport;

namespace RimChronicles.Tests.Core;

public class EulogyTaskTests
{
    private static readonly EulogyCase Case = new()
    {
        Card = VideoEndings.FallenEmpire,
        Enemy = "The Sun Throne",
        People =
        [
            new EpiloguePerson { Name = "Tamsin", Pronoun = "she", Deed = "founded Ashford", Dead = true },
            new EpiloguePerson { Name = "Oren", Pronoun = "he", Deed = "held the gate", Dead = true },
            new EpiloguePerson { Name = "Wren", Deed = "planted the fields", Dead = true },
            new EpiloguePerson { Name = "Jory", Deed = "kept the lamps lit" },
        ],
        Events = ["Ashford refused the Sun Throne's envoy."],
    };

    [Fact]
    public void Template_TellsTheFallAndNamesEveryone()
    {
        var text = EulogyTask.Template(Case, "Ashford");
        Assert.StartsWith("The Sun Throne took Ashford. No one was left to hold the gate.", text);
        Assert.All(Case.People, p => Assert.Contains(p.Name, text));
        Assert.Equal(3, text.Split("\n\n").Length);
    }

    [Fact]
    public void Template_PassesItsOwnChecks_ForEveryFall()
    {
        foreach (var card in VideoEndings.All.Where(e => e.Group == EndingGroup.Fall))
        {
            var c = Case with { Card = card.Id, Nemesis = card.Id == VideoEndings.FallenNemesis ? "Kael" : null, Cause = "hunger" };
            var input = WorldSummarizer.ForEulogy(c, "Ashford");
            var text = EulogyTask.Template(c, "Ashford");
            var failed = EulogyTask.Checks(c, input).Select(check => (check.Name, Result: check.Check(text))).Where(x => !x.Result.Passed).ToList();
            Assert.True(failed.Count == 0, $"{card.Id}: {string.Join("; ", failed.Select(f => f.Name))}\n{text}");
        }
    }

    [Theory]
    [InlineData(VideoEndings.FallenEmpire, false, "", "The Sun Throne took Ashford.")]
    [InlineData(VideoEndings.FallenChoir, false, "", "The mechs of The Sun Throne overran Ashford.")]
    [InlineData(VideoEndings.FallenChoir, true, "", "The last of Ashford's people went over to The Sun Throne.")]
    [InlineData(VideoEndings.FallenNemesis, false, "", "Kael, the raider Ashford had feared for so long, killed the last of its people.")]
    [InlineData(VideoEndings.FallenRaid, false, "", "Raiders of The Sun Throne overran Ashford.")]
    [InlineData(VideoEndings.FallenCaptured, false, "", "The Sun Throne carried off the last of Ashford's people.")]
    [InlineData(VideoEndings.FallenRim, false, "hunger", "Hunger took the last of Ashford's people.")]
    [InlineData(VideoEndings.FallenRim, false, "cold", "The cold took the last of Ashford's people.")]
    [InlineData(VideoEndings.FallenRim, false, "mental", "The last of Ashford's people walked away")]
    [InlineData(VideoEndings.FallenRim, false, "unknown", "The rim took the last of Ashford's people.")]
    public void Meaning_PerFall(string card, bool converted, string cause, string expected) =>
        Assert.Contains(expected, EulogyTask.Meaning(Case with { Card = card, Converted = converted, Cause = cause, Nemesis = "Kael" }, "Ashford"));

    [Fact]
    public void Meaning_WithoutAnEnemyName_StillReads()
    {
        Assert.Equal("Raiders overran Ashford. No one was left.", EulogyTask.Meaning(Case with { Card = VideoEndings.FallenRaid, Enemy = null }, "Ashford"));
        Assert.StartsWith("The Empire took Ashford.", EulogyTask.Meaning(Case with { Enemy = "" }, "Ashford"));
    }

    [Fact]
    public void Input_GivesTheFallPeopleAndEvents_AndTheChecksRequireTheFirstThreeNames()
    {
        var input = WorldSummarizer.ForEulogy(Case, "Ashford");
        Assert.Equal("The Sun Throne took Ashford. No one was left to hold the gate.", input.Variables["fall"]);
        Assert.Contains("- Oren (he): held the gate, and died", input.Variables["people"]);
        Assert.Contains("- Jory (they): kept the lamps lit", input.Variables["people"]);
        Assert.DoesNotContain("Jory (they): kept the lamps lit, and died", input.Variables["people"]);
        Assert.Equal(["Tamsin", "Oren", "Wren"], EulogyTask.Required(Case));

        var required = EulogyTask.Checks(Case, input).Single(c => c.Name == "required-text");
        Assert.False(required.Check("Tamsin and Oren were there.").Passed);
        Assert.True(required.Check("Tamsin, Oren and Wren were there.").Passed);
    }

    [Fact]
    public void Prompt_UsesExactlyTheInputVariables()
    {
        var prompt = PromptLibrary.Load(Repo.Prompts).Get(EulogyTask.TaskName);
        var input = WorldSummarizer.ForEulogy(Case, "Ashford");
        Assert.Equal(prompt.Variables.OrderBy(v => v), input.Variables.Keys.OrderBy(v => v));
    }

    [Fact]
    public void EmptyCase_StillRenders()
    {
        var c = new EulogyCase { Card = VideoEndings.FallenRim };
        var input = WorldSummarizer.ForEulogy(c, "Ashford");
        Assert.Equal("- (none named)", input.Variables["people"]);
        Assert.Equal("- (none recorded)", input.Variables["events"]);
        Assert.Contains("Many hands built Ashford", EulogyTask.Template(c, "Ashford"));
    }
}
