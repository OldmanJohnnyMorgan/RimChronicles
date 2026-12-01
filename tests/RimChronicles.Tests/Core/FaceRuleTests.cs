using RimChronicles.Core.Plots;
using RimChronicles.Core.Plots.Faces;
using RimChronicles.Core.Plots.Nemesis;

namespace RimChronicles.Tests.Core;

public class FaceRuleTests
{
    private static readonly RaidInfo Raid = new("the Venom Gang", "ImmediateAttack", Raiders: 6, HomeMap: true, Hostile: true);

    private static FaceCandidate Nemesis(string faction = "the Venom Gang", int order = 0, string? notReady = null) =>
        new(FaceKind.Nemesis, "vex", "Vex", faction, order, notReady, PlotId: "nemesis-1");

    private static FaceCandidate Raider(string faction = "the Venom Gang", int order = 0) =>
        new(FaceKind.ReturningRaider, "dakka", "Dakka", faction, order, null, GrudgeKillerId: "dakka");

    private static Plot Sighted(int beatDay)
    {
        var book = new PlotBook();
        var plot = new Plot { Template = NemesisPlot.TemplateId, Protagonist = ProtagonistSlot.ForPawn("p1", "Mara") };
        plot.SetFact(NemesisPlot.NemesisName, "Vex");
        book.Active.Add(plot);
        book.Advance(plot, NemesisArc.BeatAfter(NemesisStep.Sighting), beatDay, 10, "sighting");
        return plot;
    }

    [Theory]
    [InlineData("ImmediateAttack", 6, null)]
    [InlineData("ImmediateAttackBreachingSmart", 3, null)]
    [InlineData("EmergeFromWater", 4, null)]
    [InlineData("Siege", 6, "attack right away")]
    [InlineData("StageThenAttack", 6, "attack right away")]
    [InlineData("ImmediateAttackFriendly", 6, "attack right away")]
    [InlineData("ImmediateAttack", 2, "only 2 raiders")]
    public void OnlyRaidsThatAttackAtOnce_WithThreeOrMore_CarryAFace(string strategy, int raiders, string? problem)
    {
        var why = FaceRules.RaidProblem(Raid with { Strategy = strategy, Raiders = raiders });
        if (problem is null)
        {
            Assert.Null(why);
        }
        else
        {
            Assert.Contains(problem, why);
        }
    }

    [Fact]
    public void TheModsOwnRaids_QuestRaids_AndRaidsAwayFromHome_NeverCarryAFace()
    {
        Assert.NotNull(FaceRules.RaidProblem(Raid with { Ours = true }));
        Assert.NotNull(FaceRules.RaidProblem(Raid with { Quest = true }));
        Assert.NotNull(FaceRules.RaidProblem(Raid with { HomeMap = false }));
        Assert.NotNull(FaceRules.RaidProblem(Raid with { Hostile = false }));
    }

    [Fact]
    public void AFace_RidesOnlyWithItsOwnFaction_AndOnlyWhenReady()
    {
        Assert.Null(FaceRules.Pick([Nemesis("the Empire of Caa")], Raid, 0, 10, -1));
        Assert.Null(FaceRules.Pick([Nemesis(notReady: "too soon")], Raid, 0, 10, -1));
        Assert.Equal("vex", FaceRules.Pick([Nemesis()], Raid, 0, 10, -1)?.PawnId);
    }

    [Fact]
    public void TheChance_IsHalfForANemesis_AndLessForAReturningRaider()
    {
        Assert.NotNull(FaceRules.Pick([Nemesis()], Raid, FaceRules.NemesisChance - 0.01, 10, -1));
        Assert.Null(FaceRules.Pick([Nemesis()], Raid, FaceRules.NemesisChance, 10, -1));
        Assert.NotNull(FaceRules.Pick([Raider()], Raid, FaceRules.ReturningRaiderChance - 0.01, 10, -1));
        Assert.Null(FaceRules.Pick([Raider()], Raid, FaceRules.ReturningRaiderChance, 10, -1));
    }

    [Fact]
    public void ANemesis_ComesBeforeAReturningRaider_ThenTheOldest()
    {
        Assert.Equal(FaceKind.Nemesis, FaceRules.Pick([Raider(), Nemesis(order: 9)], Raid, 0, 10, -1)?.Kind);
        var first = Nemesis(order: 1) with { PawnId = "old" };
        Assert.Equal("old", FaceRules.Pick([Nemesis(order: 5), first], Raid, 0, 10, -1)?.PawnId);
    }

    [Fact]
    public void OneFaceADay_UnlessForced_AndForcingNeverSkipsTheRaidRules()
    {
        Assert.Null(FaceRules.Pick([Nemesis()], Raid, 0, 10, lastFaceDay: 10));
        Assert.NotNull(FaceRules.Pick([Nemesis()], Raid, 0.99, 10, lastFaceDay: 10, force: true));
        Assert.Null(FaceRules.Pick([Nemesis()], Raid with { Strategy = "Siege" }, 0, 10, -1, force: true));
    }

    [Fact]
    public void ANemesis_IsReadyForItsRaid_OnceTheMinimumGapHasPassed()
    {
        var unsighted = new Plot { Template = NemesisPlot.TemplateId };
        Assert.Contains("sighted", FaceRules.NemesisNotReady(unsighted, 5, 10));

        var plot = Sighted(beatDay: 10);
        Assert.Contains("too soon", FaceRules.NemesisNotReady(plot, 5, 14));
        Assert.Null(FaceRules.NemesisNotReady(plot, 5, 15)); // before its rolled next beat (day 20): a raid may bring it forward
    }

    [Fact]
    public void InTheChoiceBeat_ItWaitsForTheAnswerOrTheTimeout_AndNeverDuringAHunt()
    {
        var book = new PlotBook();
        var plot = Sighted(beatDay: 10);
        book.Active.Add(plot);
        book.Advance(plot, PlotBeat.Complication, 16, 5, "raid");
        Assert.Contains("next step is Choice", FaceRules.NemesisNotReady(plot, 5, 30));

        book.Advance(plot, PlotBeat.Choice, 21, NemesisArc.ChoiceTimeoutDays, "choice letter");
        Assert.Contains("answered", FaceRules.NemesisNotReady(plot, 5, 25)); // letter open until day 26
        Assert.Null(FaceRules.NemesisNotReady(plot, 5, 26)); // timed out: the colony waits

        plot.SetFact(NemesisArc.Choice, NemesisArc.ChoiceWait);
        Assert.Null(FaceRules.NemesisNotReady(plot, 5, 26));

        plot.SetFact(NemesisArc.Choice, NemesisArc.ChoiceBounty);
        Assert.Contains("BountyKill", FaceRules.NemesisNotReady(plot, 5, 30));

        plot.SetFact(NemesisArc.Choice, NemesisArc.ChoiceHunt);
        plot.SetFact(NemesisArc.HuntQuestFact, "pending");
        Assert.NotNull(FaceRules.NemesisNotReady(plot, 5, 30)); // the hunt is under way

        plot.SetFact(NemesisArc.HuntQuestFact, QuestOutcome.Fail);
        Assert.Null(FaceRules.NemesisNotReady(plot, 5, 30)); // the hunt failed: the nemesis comes back
    }
}
