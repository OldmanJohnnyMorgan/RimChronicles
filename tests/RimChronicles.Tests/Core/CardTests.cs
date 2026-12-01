using System.Text.Json.Nodes;
using System.Xml.Linq;
using RimChronicles.Core.Video;
using RimChronicles.Tests.TestSupport;

namespace RimChronicles.Tests.Core;

public class CardTests
{
    private static readonly string CardsDir = Repo.Path("Video", "Cards");

    private static CardKit Kit(bool fonts = false) => new()
    {
        Read = rel => File.Exists(Path.Combine(CardsDir, rel)) ? File.ReadAllText(Path.Combine(CardsDir, rel)) : null,
        Fonts = fonts
            ? Directory.GetFiles(Path.Combine(CardsDir, "fonts"), "*.woff2").ToDictionary(f => Path.GetFileName(f), f => Convert.ToBase64String(File.ReadAllBytes(f)))
            : new Dictionary<string, string>(),
    };

    private static JsonObject Export(string card)
    {
        var ending = VideoEndings.TryGet(card, out var e) ? e! : VideoEndings.Get(VideoEndings.StorySoFar);
        var epilogue = string.Join("\n\n", Enumerable.Repeat("Ashford was two people and a wall, and for a while that was enough. The fields came in, and the raiders went home.", 4));
        return new JsonObject
        {
            ["header"] = new JsonObject
            {
                ["colony"] = "Ashford", ["card"] = card, ["card_title"] = ending.Title,
                ["founded"] = new JsonObject { ["day"] = 0, ["date"] = "1st of Aprimay, 5500" },
                ["ended"] = new JsonObject { ["day"] = 40, ["date"] = "11th of Jugust, 5500" },
                ["reporter"] = new JsonObject { ["name"] = "Ilse Varrow" },
            },
            ["pawns"] = new JsonArray(
                new JsonObject { ["id"] = "pawn-1", ["name"] = "Tamsin", ["founder"] = true, ["role"] = "Colonist", ["dead"] = true, ["died_day"] = 40 },
                new JsonObject { ["id"] = "pawn-2", ["name"] = "Oren & Sons", ["role"] = "Protagonist" }),
            ["entries"] = new JsonArray(
                new JsonObject { ["type"] = "appearance", ["pawn"] = "pawn-1", ["hair_style"] = "bun", ["beard"] = false, ["apparel"] = "duster", ["gear"] = "rifle" },
                new JsonObject { ["type"] = "appearance", ["pawn"] = "pawn-2", ["hair_style"] = "bald", ["beard"] = true, ["apparel"] = "imperial", ["gear"] = "staff" },
                new JsonObject { ["type"] = "field_report", ["outlet"] = "the Rim Dispatch", ["outcome"] = "Hosted", ["start_day"] = 10, ["end_day"] = 12, ["moments"] = new JsonArray("A raid hit the colony on day 11") },
                new JsonObject { ["type"] = "field_report", ["outlet"] = "the Rim Dispatch", ["outcome"] = "Refused", ["day"] = 20, ["moments"] = new JsonArray() }),
            ["sealed"] = card == VideoEndings.StorySoFar ? null : new JsonObject
            {
                ["ending"] = new JsonObject { ["id"] = card, ["meaning"] = "The Sun Throne took Ashford. No one was left to hold the gate." },
                ["memorial"] = new JsonArray("pawn-1"),
                ["epilogue"] = new JsonObject { ["text"] = epilogue },
            },
        };
    }

    public static TheoryData<string> Endings() => new(VideoEndings.All.Select(e => e.Id));

    [Theory]
    [MemberData(nameof(Endings))]
    public void EveryEndingCard_IsValidSvg_WithEverySlotFilled(string card)
    {
        var cards = CardWriter.All(Export(card), Kit());
        Assert.Contains(cards, c => c.Name == $"02-ending-{card}.svg");
        foreach (var (name, svg) in cards)
        {
            Assert.DoesNotContain("{{", svg);
            var doc = XDocument.Parse(svg);
            Assert.Equal("svg", doc.Root!.Name.LocalName);
            Assert.EndsWith(".svg", name);
        }
    }

    [Fact]
    public void EveryCard_HasAScene_AndEveryLayerExists()
    {
        var scenes = JsonNode.Parse(File.ReadAllText(Path.Combine(CardsDir, "scenes.json")))!["scenes"]!.AsObject();
        Assert.Equal(VideoEndings.All.Select(e => e.Id).Order(), scenes.Select(s => s.Key).Order());
        foreach (var (_, scene) in scenes)
        {
            Assert.All(scene!["layers"]!.AsArray(), l => Assert.True(File.Exists(Path.Combine(CardsDir, "layers", $"{(string?)l}.svg")), $"layer {(string?)l}"));
        }
    }

    [Fact]
    public void TheCardSet_ForAFall()
    {
        var names = CardWriter.All(Export(VideoEndings.FallenEmpire), Kit()).Select(c => c.Name).ToList();
        Assert.Equal(["01-title.svg", "02-ending-fallen-empire.svg", "03-memorial.svg", "10-pawn-tamsin.svg", "11-pawn-oren-sons.svg",
            "20-report-10.svg", "21-report-20.svg", "99-credits.svg"], names);
    }

    [Fact]
    public void TheStorySoFar_HasNoMemorial()
    {
        var names = CardWriter.All(Export(VideoEndings.StorySoFar), Kit()).Select(c => c.Name).ToList();
        Assert.DoesNotContain("03-memorial.svg", names);
        Assert.Contains("02-ending-story-so-far.svg", names);
    }

    [Fact]
    public void Text_IsEscaped_Wrapped_AndCut()
    {
        var cards = CardWriter.All(Export(VideoEndings.FallenEmpire), Kit());
        Assert.Contains("OREN &amp; SONS", cards.Single(c => c.Name == "11-pawn-oren-sons.svg").Svg);
        var ending = cards.Single(c => c.Name.StartsWith("02-", StringComparison.Ordinal)).Svg;
        Assert.Contains("…</tspan>", ending); // the long epilogue is cut to fit above the scene
        Assert.DoesNotContain(">…</tspan>", ending); // the ellipsis ends a line of text, not a line of its own
        Assert.Contains(">\u00a0</tspan>", ending); // a blank line between paragraphs

        var lines = CardWriter.Wrap("one two three four five six\n\nseven", 9);
        Assert.Equal(["one two", "three", "four five", "six", "", "seven"], lines);
    }

    [Fact]
    public void Fonts_AreEmbedded_WhenGiven()
    {
        var svg = CardWriter.All(Export(VideoEndings.Imperial), Kit(fonts: true))[0].Svg;
        Assert.Contains("font-family:'Anton'", svg);
        Assert.Contains("data:font/woff2;base64,", svg);
    }

    [Theory]
    [InlineData("#808080", 0.5, "#404040")]
    [InlineData("#808080", 3.0, "#ffffff")]
    public void Shade(string hex, double k, string expected) => Assert.Equal(expected, CardWriter.Shade(hex, k));

    /// <summary>Writes every card for a fall and a victory when VIDEO_SAMPLE_DIR is set, to look at by hand.</summary>
    [Fact]
    public void Sample_Cards()
    {
        if (Environment.GetEnvironmentVariable("VIDEO_SAMPLE_DIR") is not { Length: > 0 } dir)
        {
            return;
        }

        foreach (var card in VideoEndings.All.Select(e => e.Id))
        {
            var folder = Path.Combine(dir, "cards", card);
            Directory.CreateDirectory(folder);
            foreach (var (name, svg) in CardWriter.All(Export(card), Kit(fonts: true)))
            {
                File.WriteAllText(Path.Combine(folder, name), svg);
            }
        }
    }
}
