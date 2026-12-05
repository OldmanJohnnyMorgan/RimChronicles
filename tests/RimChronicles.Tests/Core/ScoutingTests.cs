using RimChronicles.Core.Crisis.Pieces;
using RimChronicles.Core.Crisis;
using RimChronicles.Core.Persistence;
using RimChronicles.Tests.TestSupport;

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

    [Fact]
    public void Traps_AreKeptApartFromDoors_AndOnlyTheEscapeesCount()
    {
        var log = new ScoutLog();
        log.Saw(1, 5, 5);
        log.Saw(1, 6, 6, ScoutLog.Trap);
        log.Saw(2, 7, 7, ScoutLog.Trap);
        log.GotAway(1);
        Assert.Equal([(5, 5)], log.Report(0, 0));
        Assert.Equal([(6, 6)], log.TrapReport(0, 0));
        Assert.Equal(2, log.SeenTraps.Count());
        Assert.Single(log.Seen);
    }

    [Fact]
    public void ADoorAndATrapOnOneCell_AreTwoSightings()
    {
        var log = new ScoutLog();
        Assert.True(log.Saw(1, 5, 5));
        Assert.True(log.Saw(1, 5, 5, ScoutLog.Trap));
        Assert.Equal(2, log.SeenBy(1));
    }

    [Fact]
    public void Repair_TreatsOldSightingsAsDoors()
    {
        var log = new ScoutLog { Scouts = [1, 1], Xs = [1, 2], Zs = [1, 2], Kinds = null!, Escaped = [1] };
        log.Repair();
        Assert.Equal([0, 0], log.Kinds);
        Assert.Equal(2, log.Report(0, 0).Count);
        Assert.Empty(log.TrapReport(0, 0));
    }

    [Theory]
    [InlineData(3, -1, 0f, true)] // a corridor lined with traps
    [InlineData(2, 60, 50f, false)] // a short way round
    [InlineData(0, 120, 60f, true)] // a snaking corridor: 60 cells extra, twice the straight line
    [InlineData(0, 300, 260f, false)] // a long map with a small detour: only 15% longer
    [InlineData(0, -1, 60f, false)] // no route found
    public void KillBox(int traps, int pathCells, float straight, bool expected) =>
        Assert.Equal(expected, KillBoxRules.IsKillBox(traps, pathCells, straight));

    [Fact]
    public void TheDefencesReport_IsSaved_AndReplacesTheLast()
    {
        var state = new CrisisState();
        state.LearnedDefences(Enumerable.Range(0, 50).Select(i => (i, i)), killBox: true, today: 30);
        Assert.Equal(CrisisState.MaxTraps, state.Traps.Count);
        var before = state.Traps;
        state.LearnedDefences([(1, 2)], killBox: false, today: 31);
        Assert.NotSame(before, state.Traps); // replaced, never changed in place (read off the main thread)
        Assert.Equal(40, before.Count);

        var saving = new DictionaryArchive(ArchiveMode.Saving);
        state.Expose(saving);
        var loaded = new CrisisState();
        loaded.Expose(new DictionaryArchive(ArchiveMode.Loading, saving.Data));
        Assert.Equal((1, 2, 31, false), (loaded.Traps[0].X, loaded.Traps[0].Z, loaded.TrapsDay, loaded.KillBox));
    }

    [Fact]
    public void AnOlderSave_HasNoTrapsAndNoKillBox()
    {
        var loaded = new CrisisState();
        loaded.Expose(new DictionaryArchive(ArchiveMode.Loading, new DictionaryArchive(ArchiveMode.Saving).Data));
        Assert.Empty(loaded.Traps);
        Assert.Equal(-1, loaded.TrapsDay);
        Assert.False(loaded.KillBox);
    }

    [Theory]
    [InlineData(0, 0, ScoutOutcome.NoneEscaped)]
    [InlineData(2, 0, ScoutOutcome.SawNothing)]
    [InlineData(1, 3, ScoutOutcome.Reported)]
    public void Outcome(int escaped, int doors, ScoutOutcome expected) => Assert.Equal(expected, ScoutText.Outcome(escaped, doors));

    [Fact]
    public void Letters_SayWhatWasLearned()
    {
        var (label, text) = ScoutText.Letter(choir: false, escaped: 1, doors: 1, traps: 0, killBox: false, lastReportDay: -1);
        Assert.Equal("Scouts got away", label);
        Assert.Contains("One scout from the Empire's probing raid got away, having seen one of your doors up close.", text);

        (label, text) = ScoutText.Letter(choir: true, escaped: 3, doors: 4, traps: 0, killBox: false, lastReportDay: -1);
        Assert.Equal("The Choir has your doors", label);
        Assert.Contains("3 machines from the Hollow Choir's probing swarm got away, having seen 4 of your doors", text);

        (label, text) = ScoutText.Letter(choir: false, escaped: 0, doors: 0, traps: 0, killBox: false, lastReportDay: 12);
        Assert.Equal("No scouts got away", label);
        Assert.Contains("None of the Empire's probing raid got away.", text);
        Assert.Contains("report from day 12", text);

        (label, text) = ScoutText.Letter(choir: true, escaped: 2, doors: 0, traps: 0, killBox: false, lastReportDay: -1);
        Assert.Equal("Scouts saw nothing", label);
        Assert.StartsWith("The Hollow Choir's probing swarm got away", text);
        Assert.Contains("will have to guess", text);

        (label, text) = ScoutText.Letter(choir: false, escaped: 2, doors: 1, traps: 4, killBox: true, lastReportDay: -1);
        Assert.Equal("They found the kill box", label);
        Assert.Contains("having seen one of your doors and 4 of your traps up close", text);
        Assert.Contains("never set them off", text);
        Assert.Contains("come through the walls", text);

        (_, text) = ScoutText.Letter(choir: true, escaped: 1, doors: 0, traps: 1, killBox: false, lastReportDay: -1);
        Assert.Contains("having seen one of your traps up close", text);
        Assert.Contains("never set it off", text);
        Assert.DoesNotContain("camp will face", text);
        Assert.Contains("cluster drops", ScoutText.KillBoxWarning(choir: true));
    }

    // ---- the scouts' route (playtest 2026-12-05)

    [Fact]
    public void TheRing_RunsJustOutsideTheColony_AndInsideTheMap()
    {
        var centre = new Cell(100, 100);
        var buildings = Enumerable.Range(0, 20).Select(i => new Cell(100 + i, 100)).ToList();
        var radius = ScoutRoute.Radius(centre, buildings);
        Assert.Equal(18 + ScoutRoute.Margin, radius); // the 90th-percentile building, not the farthest
        Assert.Equal(ScoutRoute.MinRadius, ScoutRoute.Radius(centre, []));

        var ring = ScoutRoute.Ring(centre, radius, 250, 250);
        Assert.Equal(ScoutRoute.Points, ring.Count);
        Assert.Equal(new Cell(128, 100), ring[0]);
        Assert.All(ring, p => Assert.InRange(Math.Sqrt(Math.Pow(p.X - 100, 2) + Math.Pow(p.Z - 100, 2)), radius - 1, radius + 1));

        var edge = ScoutRoute.Ring(new Cell(5, 5), 30, 250, 250);
        Assert.All(edge, p => Assert.True(p.X >= ScoutRoute.EdgeGap && p.Z >= ScoutRoute.EdgeGap));
    }

    [Fact]
    public void ScoutsStartWhereTheyCameIn_AndSplitBothWaysRound()
    {
        var ring = ScoutRoute.Ring(new Cell(100, 100), 30, 250, 250);
        var start = ScoutRoute.Nearest(ring, new Cell(100, 0)); // came in from the south
        Assert.Equal(new Cell(100, 70), ring[start]);

        Assert.Equal(start, ScoutRoute.Leg(0, 0, start));
        Assert.Equal(start, ScoutRoute.Leg(1, ScoutRoute.LegTicks - 1, start));
        Assert.Equal((start + 1) % ScoutRoute.Points, ScoutRoute.Leg(0, ScoutRoute.LegTicks, start));
        Assert.Equal((start + ScoutRoute.Points - 1) % ScoutRoute.Points, ScoutRoute.Leg(1, ScoutRoute.LegTicks, start));
        Assert.Equal(start, ScoutRoute.Leg(2, ScoutRoute.LegTicks * ScoutRoute.Points, start)); // a full lap
    }
}
