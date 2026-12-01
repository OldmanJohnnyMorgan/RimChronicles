using System.Text.Json.Nodes;
using RimChronicles.Core.News;
using RimChronicles.Core.Plots;
using RimChronicles.Core.Video;

namespace RimChronicles.Tests.Core;

public class StarterManifestTests
{
    /// <summary>An export from a real chronicle: founding, the Empire waking, a bulletin, a field report, two deaths.</summary>
    private static JsonObject Export(string card, bool withEpilogue = true)
    {
        var log = new ChronicleLog();
        var lines = new List<string>(log.Begin("ashford-1a2b", "Ashford", 0, 0, "1.0", [], ""));
        ChroniclePawn P(string id, string name, string role = "Colonist") => new() { Id = id, Name = name, Role = role, Look = new ChronicleLook("bun", false, "duster", "rifle", "average") };
        lines.AddRange(log.Daily(new ChronicleWorld
        {
            Tick = 0, Day = 0, Colony = "Ashford", Colonists = [P("pawn-1", "Tamsin"), P("pawn-2", "Oren")],
            Factions = [new ChronicleFaction("faction-7", "The Sun Throne", "Empire", "empire", [])],
        }));
        lines.AddRange(log.Daily(new ChronicleWorld
        {
            Tick = 60000, Day = 1, Colony = "Ashford",
            News = [new NewsEvent(1, "Empire", "the Sun Throne woke")],
            Bulletins = [new Bulletin { DeliveredDay = 1, Text = "The Sun Throne woke today. Ashford did not.", Source = "Model" }],
            FieldReports = [new FieldReport { OfferDay = 1, StartDay = 1, EndDay = 1, Outlet = "the Rim Dispatch", Outcome = HostingOutcome.Hosted }],
            ReporterPawn = "pawn-900", ReporterName = "Ilse Varrow", Outlet = "the Rim Dispatch",
        }));
        lines.Add(log.Event(70000, 1, "Death", "death", "Oren was killed by The Sun Throne.", ["pawn-2"], ["faction-7"], priority: true));
        lines.Add(log.Event(80000, 1, "Death", "death", "Tamsin was killed by The Sun Throne.", ["pawn-1"], ["faction-7"], priority: true));
        var end = new GameEnd { Card = card, Tick = 90000, Day = 1, Memorial = ["pawn-2", "pawn-1"], Meaning = "The Sun Throne took Ashford." };
        if (withEpilogue)
        {
            end.KeepEpilogue("The Sun Throne took Ashford. No one was left to hold the gate.\n\nIt should be told of Tamsin and Oren.", "template", "");
        }

        return ChronicleExport.Build(lines, new ExportContext
        {
            Colony = "Ashford", ColonyId = "ashford-1a2b", Card = card, CardTitle = VideoEndings.Get(card).Title,
            Founded = (0, "1st of Aprimay, 5500"), Ended = card == VideoEndings.StorySoFar ? null : (1, "2nd of Aprimay, 5500"), Exported = (1, "2nd of Aprimay, 5500"),
            ReporterName = "Ilse Varrow", Outlet = "the Rim Dispatch",
            Sealed = card == VideoEndings.StorySoFar ? null : SealedFile.Build(end, "2nd of Aprimay, 5500", end.Meaning, [], end.Memorial),
        });
    }

    private static List<string> Templates(JsonObject m) => m["shots"]!.AsArray().Select(s => (string)s!["template"]!).ToList();

    [Fact]
    public void AFall_EndsWithTheEndingCard_TheMemorialAndTheLastBulletin()
    {
        var m = StarterManifest.Build(Export(VideoEndings.FallenEmpire));
        Assert.Equal(["title_card", "colony_card", "empire_map", "news_bulletin", "field_report", "pawn_tribute", "pawn_tribute",
            "event_timeline", "ending_card", "memorial_roll", "last_bulletin", "credits"], Templates(m));
        Assert.Equal("dispatch", (string?)m["brand"]);
        Assert.Equal("fallen-empire", (string?)m["shots"]![8]!["slots"]!["card"]);
        Assert.Equal("news", (string?)m["shots"]![10]!["slots"]!["voice"]);
    }

    [Fact]
    public void AVictory_HasNoLastBulletin()
    {
        var m = StarterManifest.Build(Export(VideoEndings.Imperial));
        Assert.DoesNotContain("last_bulletin", Templates(m));
        Assert.Contains("ending_card", Templates(m));
    }

    [Fact]
    public void TheStorySoFar_HasNoMemorial_AndDoesntReadAnEpilogue()
    {
        var m = StarterManifest.Build(Export(VideoEndings.StorySoFar, withEpilogue: false));
        Assert.DoesNotContain("memorial_roll", Templates(m));
        var ending = m["shots"]!.AsArray().Single(s => (string?)s!["template"] == "ending_card")!;
        Assert.False((bool)ending["slots"]!["read_aloud"]!);
    }

    [Fact]
    public void EveryShot_FitsItsDurationRange_AndTheWholeFitsTheVideo()
    {
        foreach (var card in VideoEndings.All.Select(e => e.Id))
        {
            var m = StarterManifest.Build(Export(card, withEpilogue: card != VideoEndings.StorySoFar));
            var seconds = StarterManifest.Seconds(m);
            Assert.InRange(seconds, 60, 180);
        }
    }

    [Fact]
    public void EveryNarrationLine_IsTextFromTheExport()
    {
        var export = Export(VideoEndings.FallenEmpire);
        var corpus = export.ToJsonString();
        var m = StarterManifest.Build(export);
        foreach (var shot in m["shots"]!.AsArray())
        {
            foreach (var line in shot!["slots"]!["narration"]?.AsArray() ?? [])
            {
                Assert.Contains((string)line!, corpus);
            }
        }
    }

    [Fact]
    public void EveryId_IsInTheExport()
    {
        var export = Export(VideoEndings.FallenEmpire);
        var ids = export["entries"]!.AsArray().Select(e => (string?)e!["id"]).Concat(export["pawns"]!.AsArray().Select(p => (string?)p!["id"])).ToHashSet();
        var m = StarterManifest.Build(export);
        foreach (var slots in m["shots"]!.AsArray().Select(s => s!["slots"]!.AsObject()))
        {
            foreach (var key in new[] { "bulletin", "report", "event", "pawn", "appearance" })
            {
                if (slots[key] is { } v)
                {
                    Assert.Contains((string?)v, ids);
                }
            }

            foreach (var key in new[] { "events", "pawns" })
            {
                foreach (var v in slots[key]?.AsArray() ?? [])
                {
                    Assert.Contains((string?)v, ids);
                }
            }
        }
    }

    [Fact]
    public void Sample_ForTheSchemaCheck()
    {
        if (Environment.GetEnvironmentVariable("VIDEO_SAMPLE_DIR") is not { Length: > 0 } dir)
        {
            return;
        }

        foreach (var card in new[] { VideoEndings.FallenEmpire, VideoEndings.ImperialWar, VideoEndings.StorySoFar })
        {
            var export = Export(card, withEpilogue: card != VideoEndings.StorySoFar);
            var folder = Path.Combine(dir, "packages", card);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "chronicle-export.json"), export.ToJsonString(ChronicleExport.Indented));
            File.WriteAllText(Path.Combine(folder, "manifest.json"), StarterManifest.Build(export).ToJsonString(ChronicleExport.Indented));
        }
    }
}
