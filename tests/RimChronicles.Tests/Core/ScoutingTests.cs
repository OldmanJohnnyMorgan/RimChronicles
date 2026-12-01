using RimChronicles.Core.Crisis;

namespace RimChronicles.Tests.Core;

/// <summary>The scouting rework (2026-12-01): only doors seen by scouts who got away are reported.</summary>
public class ScoutingTests
{
    [Fact]
    public void NoOneGotAway_NothingIsReported()
    {
        var log = new ScoutLog();
        log.Saw(1, 10, 10);
        log.Saw(2, 20, 20);
        Assert.Empty(log.Report(0, 0));
    }

    [Fact]
    public void OnlyTheDoorsTheEscapedScoutsSaw_AreReported()
    {
        var log = new ScoutLog();
        log.Saw(1, 10, 10);
        log.Saw(2, 20, 20);
        log.Saw(2, 30, 30);
        log.GotAway(2);
        Assert.Equal([(20, 20), (30, 30)], log.Report(0, 0));
    }

    [Fact]
    public void ADoorTwoScoutsSaw_IsReportedOnce()
    {
        var log = new ScoutLog();
        Assert.True(log.Saw(1, 5, 5));
        Assert.False(log.Saw(1, 5, 5));
        Assert.True(log.Saw(2, 5, 5));
        log.GotAway(1);
        log.GotAway(2);
        log.GotAway(2);
        Assert.Single(log.Report(0, 0));
        Assert.Single(log.Seen);
        Assert.Equal(2, log.Escaped.Count);
    }

    [Fact]
    public void TheReport_IsNearestTheStagingPointFirst_AndCapped()
    {
        var log = new ScoutLog();
        for (var i = 0; i < 10; i++)
        {
            log.Saw(1, 100 - (i * 10), 0);
        }

        log.GotAway(1);
        var report = log.Report(100, 0);
        Assert.Equal(CrisisState.MaxEntrances, report.Count);
        Assert.Equal((100, 0), report[0]);
        Assert.Equal((50, 0), report[^1]);
    }

    [Fact]
    public void Repair_DropsUnevenRows()
    {
        var log = new ScoutLog { Scouts = [1, 2], Xs = [1], Zs = [1, 2], Escaped = null! };
        log.Repair();
        Assert.Single(log.Scouts);
        Assert.Empty(log.Escaped);
    }

    [Theory]
    [InlineData(0, 0, ScoutOutcome.NoneEscaped)]
    [InlineData(2, 0, ScoutOutcome.SawNothing)]
    [InlineData(1, 3, ScoutOutcome.Reported)]
    public void Outcome(int escaped, int doors, ScoutOutcome expected) => Assert.Equal(expected, ScoutText.Outcome(escaped, doors));

    [Fact]
    public void Letters_SayWhatWasLearned()
    {
        var (label, text) = ScoutText.Letter(choir: false, escaped: 1, doorsReported: 1, lastReportDay: -1);
        Assert.Equal("Scouts got away", label);
        Assert.Contains("One scout from the Empire's probing raid got away, having seen one of your doors up close.", text);

        (label, text) = ScoutText.Letter(choir: true, escaped: 3, doorsReported: 4, lastReportDay: -1);
        Assert.Equal("The Choir has your doors", label);
        Assert.Contains("3 machines from the Hollow Choir's probing swarm got away, having seen 4 of your doors", text);

        (label, text) = ScoutText.Letter(choir: false, escaped: 0, doorsReported: 0, lastReportDay: 12);
        Assert.Equal("No scouts got away", label);
        Assert.Contains("None of the Empire's probing raid got away.", text);
        Assert.Contains("report from day 12", text);

        (label, text) = ScoutText.Letter(choir: true, escaped: 2, doorsReported: 0, lastReportDay: -1);
        Assert.Equal("Scouts saw nothing", label);
        Assert.StartsWith("The Hollow Choir's probing swarm got away", text);
        Assert.Contains("will have to guess", text);
    }
}
