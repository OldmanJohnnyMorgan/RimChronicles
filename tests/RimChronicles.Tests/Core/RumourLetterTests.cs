using RimChronicles.Core.Plots;
using RimChronicles.Core.Powers;
using RimChronicles.Core.Summaries;

namespace RimChronicles.Tests.Core;

public class RumourLetterTests
{
    [Fact]
    public void AnEmpireRumour_IsAPlotLetter_WithItsTemplateArcAndPurpose()
    {
        var c = RumourLetters.Case(Power.Empire, "the Sovereign Empire", "the Sovereign Empire demanded tribute from the Ochre Hand", "Wyrmfold");
        Assert.True(RumourLetters.Handles(c));

        var (label, text) = PlotLetterTask.Template(c, "Wyrmfold");
        Assert.Equal("Rumour: the Sovereign Empire", label);
        Assert.Contains("The Sovereign Empire demanded tribute from the Ochre Hand.", text);

        var input = WorldSummarizer.ForPlotLetter(c, "Wyrmfold");
        Assert.Contains("Awakened Empire", input.Variables["arc"]);
        Assert.Equal(RumourLetters.Purpose, input.Variables["purpose"]);
        Assert.Contains("The rumour: the Sovereign Empire demanded tribute", input.Variables["facts"]);
        Assert.Contains("Ochre", input.AllowedNames); // names in the rumour may be used
    }

    [Fact]
    public void AChoirRumour_SpeaksOfTheHum()
    {
        var c = RumourLetters.Case(Power.Choir, "The Hollow Choir", "Caravan guards swear the old mech ruins are humming again", "Wyrmfold");
        var (_, text) = PlotLetterTask.Template(c, "Wyrmfold");
        Assert.Contains("hum", text);
        Assert.Contains("Hollow Choir", WorldSummarizer.ForPlotLetter(c, "Wyrmfold").Variables["arc"]);
    }

    [Fact]
    public void OtherPlotLetters_AreUnchanged()
    {
        var c = new RimChronicles.Core.Snapshots.PlotLetterCase { Template = Power.Empire.PlotTemplateId, Step = "Envoy", Protagonist = "Wyrmfold" };
        Assert.False(RumourLetters.Handles(c));
    }
}
