using System.Text.Json;
using RimChronicles.Core.Choir;
using RimChronicles.Core.Empire;
using RimChronicles.Core.Powers;
using RimChronicles.Core.Video;
using RimChronicles.Core.War;
using RimChronicles.Tests.TestSupport;

namespace RimChronicles.Tests.Core;

public class VideoEndingTests
{
    // ---- The catalogue ----

    [Fact]
    public void Catalogue_MatchesEndingsJson_IdsGroupsTitlesSlotsAndDlc()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Repo.Path("docs", "SPEC-video-feature", "schemas", "endings.json")));
        var cards = doc.RootElement.GetProperty("cards").EnumerateArray().ToList();

        Assert.Equal(cards.Select(c => c.GetProperty("id").GetString()), VideoEndings.All.Select(e => e.Id));
        foreach (var (json, ending) in cards.Zip(VideoEndings.All))
        {
            Assert.Equal(json.GetProperty("group").GetString(), ending.Group.ToString().ToLowerInvariant());
            Assert.Equal(json.GetProperty("title").GetString(), ending.Title);
            Assert.Equal(json.GetProperty("slots").EnumerateArray().Select(s => s.GetString()), ending.Slots);
            Assert.Equal(json.TryGetProperty("needs", out var needs) ? needs.GetString() : null, ending.Needs);
        }
    }

    [Fact]
    public void Catalogue_MatchesTheSealedSchemaEnum()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Repo.Path("docs", "SPEC-video-feature", "schemas", "sealed.schema.json")));
        var ids = doc.RootElement.GetProperty("$defs").GetProperty("ending").GetProperty("properties").GetProperty("id")
            .GetProperty("enum").EnumerateArray().Select(e => e.GetString());
        Assert.Equal(VideoEndings.All.Where(e => e.Group != EndingGroup.Open).Select(e => e.Id), ids);
    }

    [Fact]
    public void Catalogue_Has22Cards_WithUniqueIds()
    {
        Assert.Equal(22, VideoEndings.All.Count);
        Assert.Equal(22, VideoEndings.All.Select(e => e.Id).Distinct().Count());
        Assert.Equal(9, VideoEndings.All.Count(e => e.Group == EndingGroup.Victory));
        Assert.Equal(6, VideoEndings.All.Count(e => e.Group == EndingGroup.Vanilla));
        Assert.Equal(6, VideoEndings.All.Count(e => e.Group == EndingGroup.Fall));
    }

    [Fact]
    public void EveryCard_IsReachable()
    {
        var reached = new HashSet<string>();
        foreach (var ending in new[] { EmpireEnding.Imperial, EmpireEnding.Resistance, EmpireEnding.Independence, ChoirEnding.Choral, ChoirEnding.Silenced, WarEnding.IndependenceTotal })
        {
            reached.Add(VideoEndings.ForMod(ending, rivalDestroyed: false)!.Id);
            reached.Add(VideoEndings.ForMod(ending, rivalDestroyed: true)!.Id);
        }

        reached.UnionWith(Enum.GetValues<VanillaEnding>().Select(v => VideoEndings.ForVanilla(v).Id));
        reached.UnionWith(Enum.GetValues<FallCause>().Select(c => VideoEndings.ForFall(c).Id));
        reached.Add(VideoEndings.StorySoFar);

        Assert.Equal(VideoEndings.All.Select(e => e.Id).Order(), reached.Order());
    }

    [Fact]
    public void DevEndings_AreFlaggedOnTheCard()
    {
        var card = VideoEndings.Get(VideoEndings.FallenRim);
        Assert.Equal("The Rim Took Them", card.CardTitle(dev: false));
        Assert.Equal("The Rim Took Them (dev)", card.CardTitle(dev: true));
    }

    [Fact]
    public void GetAndTryGet_UnknownId()
    {
        Assert.Throws<ArgumentException>(() => VideoEndings.Get("fallen-moon"));
        Assert.False(VideoEndings.TryGet("fallen-moon", out _));
        Assert.True(VideoEndings.TryGet(VideoEndings.Cerebrex, out var c));
        Assert.Equal("Odyssey", c!.Needs);
    }

    // ---- The mod's endings ----

    [Theory]
    [InlineData(EmpireEnding.Imperial, false, VideoEndings.Imperial)]
    [InlineData(EmpireEnding.Imperial, true, VideoEndings.ImperialWar)]
    [InlineData(ChoirEnding.Choral, false, VideoEndings.Choral)]
    [InlineData(ChoirEnding.Choral, true, VideoEndings.ChoralWar)]
    [InlineData(EmpireEnding.Independence, false, VideoEndings.Independence)]
    [InlineData(EmpireEnding.Independence, true, VideoEndings.IndependenceWar)]
    [InlineData(WarEnding.IndependenceTotal, true, VideoEndings.IndependenceTotal)]
    [InlineData(EmpireEnding.Resistance, false, VideoEndings.Resistance)]
    [InlineData(ChoirEnding.Silenced, false, VideoEndings.Silenced)]
    public void ModEndings_PickTheirCard(string ending, bool rivalDestroyed, string card) =>
        Assert.Equal(card, VideoEndings.ForMod(ending, rivalDestroyed)!.Id);

    [Fact]
    public void ModEnding_NotAnEnding_IsNull()
    {
        Assert.Null(VideoEndings.ForMod("", false));
        Assert.Null(VideoEndings.ForMod(WarInHeaven.DestroyedEnding, true)); // a destroyed power isn't the game's ending
    }

    [Fact]
    public void ModEndings_VictoryTitlesMatchTheEpilogueHeadlines()
    {
        // The card and the in-game victory screen say the same thing (case aside).
        foreach (var ending in new[] { EmpireEnding.Imperial, EmpireEnding.Resistance, EmpireEnding.Independence, ChoirEnding.Choral, ChoirEnding.Silenced, WarEnding.IndependenceTotal })
        {
            Assert.Equal(EpilogueTask.Headline(ending), VideoEndings.ForMod(ending, false)!.Title, StringComparer.OrdinalIgnoreCase);
        }
    }

    // ---- Falls ----

    private static readonly string EmpireId = Power.Empire.Id;
    private static readonly string ChoirId = Power.Choir.Id;

    [Fact]
    public void Fall_FinalAssaultOn_IsTheEmpire_EvenIfTheLastDeathWasHunger()
    {
        var r = ColonyFall.Classify(
            [new("pawn-1", Fate.Killed, Culprit.Empire, "faction-7"), new("pawn-2", Fate.Died, Cause: RimCause.Hunger)], EmpireId);
        Assert.Equal(FallCause.Empire, r.Cause);
        Assert.Equal("faction-7", r.Faction);
        Assert.Equal(VideoEndings.FallenEmpire, r.Card.Id);
    }

    [Fact]
    public void Fall_FinalChorusOn_IsTheChoir_WithTheOperationsFaction()
    {
        var r = ColonyFall.Classify([new("pawn-1", Fate.Killed, Culprit.Choir)], ChoirId, "faction-9");
        Assert.Equal(FallCause.Choir, r.Cause);
        Assert.Equal("faction-9", r.Faction);
    }

    [Fact]
    public void Fall_AnyoneConverted_IsTheChoir()
    {
        var r = ColonyFall.Classify(
            [new("pawn-1", Fate.Killed, Culprit.Faction, "faction-3"), new("pawn-2", Fate.Converted, Culprit.Choir, "faction-9")]);
        Assert.Equal(FallCause.Choir, r.Cause);
        Assert.True(r.Converted);
        Assert.Equal("faction-9", r.Faction);
    }

    [Fact]
    public void Fall_PowerOutranksARaid_AndTheMostTakenPowerWins()
    {
        var r = ColonyFall.Classify(
        [
            new("pawn-1", Fate.Killed, Culprit.Choir, "faction-9"),
            new("pawn-2", Fate.Killed, Culprit.Empire, "faction-7"),
            new("pawn-3", Fate.Captured, Culprit.Empire, "faction-7"),
            new("pawn-4", Fate.Killed, Culprit.Faction, "faction-3"),
        ]);
        Assert.Equal(FallCause.Empire, r.Cause);
        Assert.Equal("faction-7", r.Faction);
    }

    [Fact]
    public void Fall_PowersTied_TheLatestWins()
    {
        var r = ColonyFall.Classify([new("pawn-1", Fate.Killed, Culprit.Empire, "faction-7"), new("pawn-2", Fate.Killed, Culprit.Choir, "faction-9")]);
        Assert.Equal(FallCause.Choir, r.Cause);
    }

    [Fact]
    public void Fall_Nemesis_NamesThem()
    {
        var r = ColonyFall.Classify(
        [
            new("pawn-1", Fate.Killed, Culprit.Faction, "faction-3"),
            new("pawn-2", Fate.Killed, Culprit.Faction, "faction-3", ByNemesis: true, Nemesis: "pawn-66"),
        ]);
        Assert.Equal(FallCause.Nemesis, r.Cause);
        Assert.Equal("pawn-66", r.Nemesis);
        Assert.Equal("faction-3", r.Faction);
        Assert.Equal(VideoEndings.FallenNemesis, r.Card.Id);
    }

    [Fact]
    public void Fall_ImperialNemesis_CountsAsTheEmpire()
    {
        var r = ColonyFall.Classify([new("pawn-1", Fate.Killed, Culprit.Empire, "faction-7", ByNemesis: true, Nemesis: "pawn-66")]);
        Assert.Equal(FallCause.Empire, r.Cause);
    }

    [Fact]
    public void Fall_AllTakenNoneDead_IsCaptured()
    {
        var r = ColonyFall.Classify([new("pawn-1", Fate.Captured, Culprit.Faction, "faction-3"), new("pawn-2", Fate.Kidnapped, Culprit.Faction, "faction-4")]);
        Assert.Equal(FallCause.Captured, r.Cause);
        Assert.Equal("faction-4", r.Faction);
        Assert.Equal(VideoEndings.FallenCaptured, r.Card.Id);
    }

    [Fact]
    public void Fall_SomeKilledByRaiders_IsARaid_ByTheFactionThatKilledMost()
    {
        var r = ColonyFall.Classify(
        [
            new("pawn-1", Fate.Killed, Culprit.Faction, "faction-3"),
            new("pawn-2", Fate.Killed, Culprit.Faction, "faction-3"),
            new("pawn-3", Fate.Kidnapped, Culprit.Faction, "faction-4"),
        ]);
        Assert.Equal(FallCause.Raid, r.Cause);
        Assert.Equal("faction-3", r.Faction);
        Assert.Equal(VideoEndings.FallenRaid, r.Card.Id);
    }

    [Theory]
    [InlineData(RimCause.Hunger)]
    [InlineData(RimCause.Cold)]
    [InlineData(RimCause.Disease)]
    [InlineData(RimCause.Accident)]
    public void Fall_NoOneToBlame_IsTheRim_WithTheLastDeathsCause(RimCause cause)
    {
        var r = ColonyFall.Classify([new("pawn-1", Fate.Died, Cause: RimCause.Heat), new("pawn-2", Fate.Died, Cause: cause)]);
        Assert.Equal(FallCause.Rim, r.Cause);
        Assert.Equal(cause, r.RimCause);
        Assert.Null(r.Faction);
        Assert.Equal(VideoEndings.FallenRim, r.Card.Id);
    }

    [Fact]
    public void Fall_Animals_IsTheRim()
    {
        var r = ColonyFall.Classify([new("pawn-1", Fate.Killed, Culprit.Animal)]);
        Assert.Equal(FallCause.Rim, r.Cause);
        Assert.Equal(RimCause.Animals, r.RimCause);
    }

    [Fact]
    public void Fall_LastOneWalkedOff_IsTheRim_Mental()
    {
        var r = ColonyFall.Classify([new("pawn-1", Fate.Left)]);
        Assert.Equal(FallCause.Rim, r.Cause);
        Assert.Equal(RimCause.Mental, r.RimCause);
    }

    [Fact]
    public void Fall_NoFatesKnown_IsTheRim_Unknown()
    {
        var r = ColonyFall.Classify([]);
        Assert.Equal(FallCause.Rim, r.Cause);
        Assert.Equal(RimCause.Unknown, r.RimCause);
    }
}
