using System.Text.Json.Nodes;

namespace RimChronicles.Core.Video;

/// <summary>Where the package's fixed files come from: the mod's <c>Video/</c> folder (README, BRIEF, TERMS, cards) and
/// the shot-list schema. Paths are relative; null means the file isn't there.</summary>
public sealed class PackageKit
{
    /// <summary>Reads a file under <c>Video/</c>, such as <c>README.txt</c> or <c>Cards/layers/core.svg</c>.</summary>
    public required Func<string, string?> ReadVideo { get; init; }

    /// <summary>The text of <c>manifest.schema.json</c>, or null.</summary>
    public string? Schema { get; init; }

    /// <summary>The card fonts as base64, by file name.</summary>
    public IReadOnlyDictionary<string, string> Fonts { get; init; } = new Dictionary<string, string>();

    public string RepoUrl { get; init; } = VideoPackage.RepoUrl;
}

/// <summary>
/// The video package (video plan V5–V7): every file the Export for video button writes, built from the export, so the
/// game and the harness's <c>video-gen</c> (V12) write the same package. The caller writes the files.
/// </summary>
public static class VideoPackage
{
    public const string RepoUrl = "https://github.com/OldmanJohnnyMorgan/RimChronicles";

    /// <summary>The files, as (path relative to the package folder, text), in the order to write them.</summary>
    public static IReadOnlyList<(string Path, string Text)> Files(JsonObject export, PackageKit kit)
    {
        var files = new List<(string, string)> { ("chronicle-export.json", export.ToJsonString(ChronicleExport.Indented)) };
        var slots = Slots(export, kit.RepoUrl);
        foreach (var name in new[] { "README.txt", "BRIEF.md", "TERMS.txt" })
        {
            if (kit.ReadVideo(name) is { } text)
            {
                files.Add((name, Fill(text, slots)));
            }
        }

        if (kit.Schema is { } schema)
        {
            files.Add(("manifest.schema.json", schema));
        }

        files.Add(("submission.json", BlankSubmission().ToJsonString(ChronicleExport.Indented)));
        files.Add(("manifest.json", StarterManifest.Build(export).ToJsonString(ChronicleExport.Indented)));
        var cards = new CardKit { Read = rel => kit.ReadVideo("Cards/" + rel), Fonts = kit.Fonts };
        foreach (var (name, svg) in CardWriter.All(export, cards))
        {
            files.Add(("cards/" + name, svg));
        }

        if (kit.ReadVideo("Cards/fonts/OFL.txt") is { } ofl)
        {
            files.Add(("cards/FONTS-OFL.txt", ofl));
        }

        return files;
    }

    /// <summary>The <c>{{slot}}</c> values for README, BRIEF and TERMS, from the export's header.</summary>
    public static Dictionary<string, string> Slots(JsonObject export, string repoUrl = RepoUrl)
    {
        var h = export["header"] as JsonObject ?? [];
        string S(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : n?.ToString() ?? "";
        return new Dictionary<string, string>
        {
            ["colony"] = S(h["colony"]), ["card"] = S(h["card"]), ["card_title"] = S(h["card_title"]),
            ["founded_day"] = S(h["founded"]?["day"]), ["last_day"] = S(h["ended"]?["day"] ?? h["exported"]?["day"]),
            ["reporter"] = S(h["reporter"]?["name"]), ["outlet"] = S(h["reporter"]?["outlet"]), ["repo"] = repoUrl,
        };
    }

    public static string Fill(string template, IReadOnlyDictionary<string, string> slots)
    {
        foreach (var (key, value) in slots)
        {
            template = template.Replace("{{" + key + "}}", value, StringComparison.Ordinal);
        }

        return template;
    }

    public static JsonObject BlankSubmission() => new()
    {
        ["submission_version"] = 1,
        ["terms"] = "TERMS.txt, consent version 1",
        ["credit"] = new JsonObject { ["name"] = "Anonymous", ["channel"] = "" },
        ["reply_to"] = "",
        ["notes"] = "",
        ["consent"] = new JsonObject { ["consent_version"] = 1, ["agree_terms"] = false, ["age_ok"] = false, ["own_game"] = false },
    };
}
