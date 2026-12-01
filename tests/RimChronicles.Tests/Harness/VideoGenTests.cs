using System.Text.Json.Nodes;
using RimChronicles.Core.Video;
using RimChronicles.Eval.Video;
using RimChronicles.Tests.TestSupport;

namespace RimChronicles.Tests.Harness;

public class VideoGenTests
{
    public static TheoryData<string> Cards() => new(VideoEndings.All.Select(e => e.Id));

    [Theory]
    [MemberData(nameof(Cards))]
    public void EveryCard_GetsAStory_EndingOnThatCard(string card)
    {
        var export = VideoGenCommand.Export(VideoEndings.Get(card), new Random(1));
        Assert.Equal(card, (string?)export["header"]!["card"]);
        var entries = export["entries"]!.AsArray();
        Assert.Contains(entries, e => (string?)e!["type"] == "bulletin");
        Assert.Contains(entries, e => (string?)e!["type"] == "field_report");
        Assert.Contains(entries, e => (string?)e!["type"] == "plot");
        if (card == VideoEndings.StorySoFar)
        {
            Assert.Null(export["sealed"]);
            return;
        }

        var ending = export["sealed"]!["ending"]!;
        Assert.Equal(card, (string?)ending["id"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)export["sealed"]!["epilogue"]!["text"]));
        if (VideoEndings.Get(card).Group == EndingGroup.Fall)
        {
            Assert.NotEmpty(ending["last_pawns"]!.AsArray());
            Assert.NotEmpty(export["sealed"]!["memorial"]!.AsArray());
        }
    }

    [Fact]
    public void TheSameSeed_GivesTheSameStory()
    {
        var a = VideoGenCommand.Export(VideoEndings.Get(VideoEndings.FallenRim), new Random(7)).ToJsonString();
        var b = VideoGenCommand.Export(VideoEndings.Get(VideoEndings.FallenRim), new Random(7)).ToJsonString();
        Assert.Equal(a, b);
    }

    [Fact]
    public void ThePackage_HasEveryFile_WithTheSlotsFilled()
    {
        var video = Repo.Path("Video");
        var kit = new PackageKit
        {
            ReadVideo = rel => File.Exists(Path.Combine(video, rel)) ? File.ReadAllText(Path.Combine(video, rel)) : null,
            Schema = "{}",
        };
        var files = VideoPackage.Files(VideoGenCommand.Export(VideoEndings.Get(VideoEndings.Imperial), new Random(1)), kit).ToDictionary(f => f.Path, f => f.Text);
        foreach (var name in new[] { "chronicle-export.json", "README.txt", "BRIEF.md", "TERMS.txt", "manifest.schema.json", "submission.json", "manifest.json", "cards/FONTS-OFL.txt" })
        {
            Assert.True(files.ContainsKey(name), name);
        }

        Assert.Contains(files.Keys, k => k == "cards/02-ending-imperial.svg");
        foreach (var name in new[] { "README.txt", "BRIEF.md", "TERMS.txt" })
        {
            Assert.DoesNotContain("{{", files[name]);
        }

        Assert.False((bool)JsonNode.Parse(files["submission.json"])!["consent"]!["agree_terms"]!);
    }

    [Theory]
    [MemberData(nameof(Cards))]
    public void TheNews_NamesTheDirection_TheMapPutsTheCapitalIn(string card)
    {
        var export = VideoGenCommand.Export(VideoEndings.Get(card), new Random(3));
        var woke = export["entries"]!.AsArray().First(e => (string?)e!["type"] == "power" && (string?)e!["power"] == "empire")!;
        var capital = export["world"]!["places"]!.AsArray().First(p => (string?)p!["id"] == "place-301")!;
        Assert.Contains($"in the {VideoGenCommand.Compass((int)capital["heading"]!)} ", (string)woke["text"]!);
        Assert.NotNull(export["world"]!["home"]);
    }

    [Theory]
    [InlineData(0, "north")]
    [InlineData(22, "north")]
    [InlineData(23, "north-east")]
    [InlineData(270, "west")]
    [InlineData(338, "north")]
    [InlineData(-45, "north-west")]
    public void Compass(int heading, string word) => Assert.Equal(word, VideoGenCommand.Compass(heading));
}
