using System.Text.Json;
using System.Text.Json.Nodes;
using RimChronicles.Core.News;
using RimChronicles.Core.Video;

namespace RimChronicles.Tests.Core;

public class ExportTests
{
    /// <summary>A small colony's chronicle: founded on day 0, a death on day 30, the fall on day 40, then an afterword.</summary>
    private static (List<string> Lines, GameEnd End) Story()
    {
        var log = new ChronicleLog();
        var lines = new List<string>(log.Begin("ashford-1a2b", "Ashford", 0, 0, "1.0", ["Royalty"], "Cassandra"));
        ChroniclePawn P(string id, string name) => new() { Id = id, Name = name, Pronoun = "she", Look = new ChronicleLook("bun", false, "duster", "rifle", "average") };
        lines.AddRange(log.Daily(new ChronicleWorld
        {
            Tick = 0, Day = 0, Colony = "Ashford", Population = 2, Wealth = 100, Colonists = [P("pawn-1", "Tamsin"), P("pawn-2", "Oren")],
            Factions = [new ChronicleFaction("faction-0", "Ashford", "Colony", null, []), new ChronicleFaction("faction-7", "The Sun Throne", "Empire", "empire", [])],
        }));
        for (var day = 1; day <= 40; day++)
        {
            lines.AddRange(log.Daily(new ChronicleWorld { Tick = day * 60000, Day = day, Colony = "Ashford", News = [new NewsEvent(day, "Weather", $"it rained on day {day}")] }));
        }

        lines.Add(log.Event(30 * 60000 + 5, 30, "Death", "death", "Oren was killed by The Sun Throne.", ["pawn-2"], ["faction-7"], priority: true));
        lines.Add(log.Event(40 * 60000 + 5, 40, "Death", "death", "Tamsin was killed by The Sun Throne.", ["pawn-1"], ["faction-7"], priority: true));
        var end = new GameEnd
        {
            Card = VideoEndings.FallenEmpire, Tick = 40 * 60000 + 10, Day = 40, Faction = "faction-7", Meaning = "The Sun Throne took Ashford.",
            LastPawns = ["pawn-2", "pawn-1"], Memorial = ["pawn-2", "pawn-1"],
            Fates = [new FateRecord { Pawn = "pawn-2", Fate = Fate.Killed, By = Culprit.Empire, Faction = "faction-7" }, new FateRecord { Pawn = "pawn-1", Fate = Fate.Killed, By = Culprit.Empire, Faction = "faction-7" }],
        };
        lines.Add(log.Book(end.Tick, 40, "Sealed", end.Card, "Book 1 of Ashford ended."));
        lines.Add(log.Event(end.Tick + 100, 41, "Joined", "positive", "A wanderer joined Ashford.", ["pawn-3"]));
        return (lines, end);
    }

    private static ExportContext Context(GameEnd? end, JsonObject? sealedJson) => new()
    {
        Colony = "Ashford", ColonyId = "ashford-1a2b", Card = end?.Card ?? VideoEndings.StorySoFar, CardTitle = end?.CardTitle ?? "The Story So Far",
        Founded = (0, "1st of Aprimay, 5500"), Ended = end is null ? null : (end.Day, "11th of Jugust, 5500"), Exported = (41, "12th of Jugust, 5500"),
        ReporterName = "Ilse Varrow", Outlet = "the Rim Dispatch", Sealed = sealedJson, AfterwordFromTick = end?.Tick ?? -1, Dlc = ["Royalty"],
    };

    [Fact]
    public void Sealed_HasTheSchemasFields_AndFallsBackToTheMeaning()
    {
        var (_, end) = Story();
        var json = SealedFile.Build(end, "11th of Jugust, 5500", end.Meaning, [], end.Memorial);
        Assert.Equal(1, (int)json["sealed_version"]!);
        Assert.Equal("fallen-empire", (string?)json["ending"]!["id"]);
        Assert.Equal("Fallen to the Empire", (string?)json["ending"]!["title"]);
        Assert.Equal("The Sun Throne took Ashford.", (string?)json["epilogue"]!["text"]);
        Assert.Equal("template", (string?)json["epilogue"]!["source"]);
        Assert.Equal("killed", (string?)json["ending"]!["fates"]![0]!["fate"]);
        Assert.Equal("faction-7", (string?)json["ending"]!["fates"]![0]!["by"]);
        Assert.Equal(2, json["memorial"]!.AsArray().Count);

        end.KeepEpilogue("Ashford was two people and a wall.", "model", "eulogy/v1");
        json = SealedFile.Build(end, "d", end.Meaning, [], end.Memorial);
        Assert.Equal("model", (string?)json["epilogue"]!["source"]);
        Assert.Equal("eulogy/v1", (string?)json["epilogue"]!["prompt"]);
        Assert.Equal("sealed.json", SealedFile.FileName(1));
        Assert.Equal("sealed-book-2.json", SealedFile.FileName(2));
    }

    [Fact]
    public void Export_GathersFactionsAndPawns_MarksTheDead_AndSplitsTheAfterword()
    {
        var (lines, end) = Story();
        var sealedJson = SealedFile.Build(end, "d", end.Meaning, [], end.Memorial);
        var export = ChronicleExport.Build(lines, Context(end, sealedJson));

        Assert.Equal(1, (int)export["export_version"]!);
        var header = export["header"]!;
        Assert.Equal("fallen-empire", (string?)header["card"]);
        Assert.Equal("dispatch", (string?)header["brand"]);
        Assert.False((bool)header["partial"]!);
        Assert.False((bool)header["condensed"]!);
        Assert.Equal(2, export["factions"]!.AsArray().Count);
        var pawns = export["pawns"]!.AsArray();
        Assert.Equal(2, pawns.Count);
        Assert.All(pawns, p => Assert.True((bool)p!["dead"]!));
        Assert.Equal(30, (int)pawns.Single(p => (string?)p!["id"] == "pawn-2")!["died_day"]!);
        Assert.True((bool)pawns[0]!["founder"]!);

        var entries = export["entries"]!.AsArray();
        Assert.DoesNotContain(entries, e => (string?)e!["type"] is "chronicle" or "faction" or "pawn" or "book");
        Assert.Contains(entries, e => (string?)e!["kind"] == "Founding");
        Assert.Equal("A wanderer joined Ashford.", (string?)Assert.Single(export["afterword"]!.AsArray())!["text"]);
        Assert.Equal("fallen-empire", (string?)export["sealed"]!["ending"]!["id"]);
    }

    [Fact]
    public void Export_StorySoFar_HasNoSealedAndNoAfterword()
    {
        var (lines, _) = Story();
        var export = ChronicleExport.Build(lines, Context(null, null));
        Assert.Equal("story-so-far", (string?)export["header"]!["card"]);
        Assert.Null(export["sealed"]);
        Assert.Null(export["header"]!["ended"]);
        Assert.Empty(export["afterword"]!.AsArray());
    }

    [Fact]
    public void Export_AChronicleThatJoinedLate_IsPartial()
    {
        var log = new ChronicleLog();
        var lines = log.Begin("a-1", "A", 600000, 10, "1.0", [], "").ToList();
        Assert.True((bool)ChronicleExport.Build(lines, Context(null, null))["header"]!["partial"]!);
    }

    [Fact]
    public void Export_ALongColony_Condenses_KeepingPriorityEntries()
    {
        var log = new ChronicleLog();
        var lines = new List<string>(log.Begin("a-1", "A", 0, 0, "1.0", [], ""));
        for (var i = 0; i < ChronicleExport.MaxEntries + 50; i++)
        {
            lines.Add(log.Event(i, i / 10, "Tale", "neutral", $"Something small happened ({i})."));
        }

        lines.Add(log.Event(999999, 200, "Death", "death", "Tamsin died.", ["pawn-1"], priority: true));
        var export = ChronicleExport.Build(lines, Context(null, null));
        var entries = export["entries"]!.AsArray();
        Assert.True((bool)export["header"]!["condensed"]!);
        Assert.True(entries.Count < 100);
        Assert.Contains(entries, e => (string?)e!["text"] == "Tamsin died.");
        var summary = entries.First(e => (string?)e!["type"] == "summary");
        Assert.EndsWith("more.", (string?)summary!["text"]);
    }

    [Fact]
    public void Export_SkipsUnreadableLines()
    {
        var (lines, _) = Story();
        lines.Insert(3, "{ broken");
        lines.Insert(4, "[1,2]");
        var export = ChronicleExport.Build(lines, Context(null, null));
        Assert.NotEmpty(export["entries"]!.AsArray());
    }

    [Theory]
    [InlineData(VideoEndings.ShipLaunch, "The people of Ashford launched their ship and left the rim. The Sun Throne still stood when they left.")]
    [InlineData(VideoEndings.VoidEmbraced, "Tamsin embraced the void. The Sun Throne still stood.")]
    [InlineData(VideoEndings.Cerebrex, "Tamsin brought the Cerebrex core down, and the mechanoids fell quiet.")]
    [InlineData(VideoEndings.StorySoFar, "The story of Ashford goes on.")]
    public void EndingText_ForTheEndingsWithoutAnEpilogue(string card, string text) =>
        Assert.Equal(text, EndingText.Meaning(card, "Ashford", "Tamsin", ["The Sun Throne"]));

    [Fact]
    public void Export_FoldsTheWorld_PlacesWithTheirOwners()
    {
        var log = new ChronicleLog();
        var lines = new List<string>(log.Begin("ashford-1a2b", "Ashford", 0, 0, "1.0", [], ""));
        var town = new ChroniclePlace("place-303", "Saint Orrin", "faction-7", "town", 40, 50);
        var seat = new ChroniclePlace("place-301", "Aurelian Seat", "faction-7", "capital", 10, 80);
        lines.AddRange(log.Daily(new ChronicleWorld { Day = 0, Colony = "Ashford", Home = new ChronicleHome("tundra", "Flat", false, "", 0), Places = [town, seat] }));
        lines.AddRange(log.Daily(new ChronicleWorld { Tick = 60000 * 5, Day = 5, Colony = "Ashford", Places = [town with { Faction = "faction-9" }] }));
        var world = ChronicleExport.Build(lines, Context(null, null))["world"]!;
        Assert.Equal("tundra", (string?)world["home"]!["biome"]);
        var places = world["places"]!.AsArray();
        var orrin = places.Single(p => (string?)p!["id"] == "place-303")!;
        Assert.Equal("faction-9", (string?)orrin["faction"]);
        Assert.Equal([0, 5], orrin["owners"]!.AsArray().Select(o => (int)o!["day"]!));
        Assert.Equal(40, (int)orrin["heading"]!);
        Assert.Equal(5, (int)places.Single(p => (string?)p!["id"] == "place-301")!["gone_day"]!);
        Assert.Empty(ChronicleExport.Build([], Context(null, null))["world"]!["places"]!.AsArray());
    }

    [Fact]
    public void Meanings_OpenWithACapital_WhenANameStartsWithThe()
    {
        Assert.StartsWith("The Red Knives carried off", EulogyTask.Meaning(new RimChronicles.Core.Snapshots.EulogyCase { Card = VideoEndings.FallenCaptured, Enemy = "the Red Knives" }, "Ashford"));
        Assert.StartsWith("The Hollow Choir won", RimChronicles.Core.Empire.EpilogueTask.Meaning(
            new RimChronicles.Core.Snapshots.EpilogueCase { Ending = RimChronicles.Core.Choir.ChoirEnding.Choral, Empire = "the Hollow Choir", Rival = "The Sun Throne" }, "Ashford"));
        Assert.Equal("", EndingText.UpperFirst(""));
    }

    /// <summary>Writes a sample package's JSON when VIDEO_SAMPLE_DIR is set, to check against the JSON schemas by hand.</summary>
    [Fact]
    public void Sample_ForTheSchemaCheck()
    {
        if (Environment.GetEnvironmentVariable("VIDEO_SAMPLE_DIR") is not { Length: > 0 } dir)
        {
            return;
        }

        var (lines, end) = Story();
        var sealedJson = SealedFile.Build(end, "11th of Jugust, 5500", end.Meaning, [], end.Memorial);
        Directory.CreateDirectory(dir);
        File.WriteAllLines(Path.Combine(dir, "chronicle.jsonl"), lines);
        File.WriteAllText(Path.Combine(dir, "sealed.json"), sealedJson.ToJsonString(ChronicleExport.Indented));
        File.WriteAllText(Path.Combine(dir, "chronicle-export.json"), ChronicleExport.Build(lines, Context(end, sealedJson)).ToJsonString(ChronicleExport.Indented));
    }
}
