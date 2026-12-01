using System.Text.Json.Nodes;

namespace RimChronicles.Core.Video;

/// <summary>
/// The starter shot list in every package (video plan V7): a 90–150 second video built from the export alone, so the
/// package renders with no AI. Every line of narration is text from the export, word for word, so nothing is invented.
/// An AI improves it; a player can render it as is.
/// </summary>
public static class StarterManifest
{
    /// <summary>Seconds a narrator takes per word, roughly, to size shots to their lines.</summary>
    public const double SecondsPerWord = 0.42;

    public static JsonObject Build(JsonObject export)
    {
        var header = export["header"]!.AsObject();
        var colony = (string?)header["colony"] ?? "";
        var card = (string?)header["card"] ?? VideoEndings.StorySoFar;
        var fell = VideoEndings.TryGet(card, out var ending) && ending!.Group == EndingGroup.Fall;
        var entries = (export["entries"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var pawns = (export["pawns"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var sealedNode = export["sealed"] as JsonObject;
        var shots = new JsonArray();

        void Shot(string template, double seconds, JsonObject slots, double min, double max) =>
            shots.Add(new JsonObject { ["template"] = template, ["duration"] = Math.Round(Math.Clamp(seconds, min, max), 1), ["slots"] = slots });

        static JsonArray Lines(IEnumerable<string> lines) => new(lines.Where(l => l.Length > 0).Select(l => (JsonNode?)JsonValue.Create(l)).ToArray());
        static double Read(IEnumerable<string> lines, double pad) => lines.Sum(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length) * SecondsPerWord + pad;
        static string Id(JsonObject e) => (string?)e["id"] ?? "";
        static string Text(JsonObject e) => (string?)e["text"] ?? "";
        IEnumerable<JsonObject> Of(string type) => entries.Where(e => (string?)e["type"] == type);

        // Title.
        var founded = (string?)header["founded"]?["date"] ?? "";
        var ended = (string?)header["ended"]?["date"] ?? (string?)header["exported"]?["date"] ?? "";
        Shot("title_card", 5, new JsonObject
        {
            ["title"] = colony, ["subtitle"] = founded.Length > 0 && ended.Length > 0 ? $"{founded} – {ended}" : founded,
        }, 4, 8);

        // The founding.
        if (Of("event").FirstOrDefault(e => (string?)e["kind"] == "Founding") is { } founding)
        {
            var lines = new[] { Text(founding) };
            Shot("colony_card", Read(lines, 4), new JsonObject { ["event"] = Id(founding), ["history"] = "colony", ["voice"] = "narrator", ["narration"] = Lines(lines) }, 6, 14);
        }

        // The powers waking: the first event of each power, and the War in Heaven if it came (the map spreads each
        // power from its own event and lights the front on the war's).
        var powers = Of("power").GroupBy(e => (string?)e["power"] ?? "").Select(g => g.First())
            .OrderBy(e => (int?)e["day"] ?? 0).Take(3).ToList();
        if (powers.Count > 0)
        {
            var lines = powers.Take(2).Select(Text).ToList();
            Shot("empire_map", Read(lines, 3), new JsonObject
            {
                ["events"] = Lines(powers.Select(Id)), ["voice"] = "narrator", ["narration"] = Lines(lines),
            }, 6, 14);
        }

        // The news desk and the correspondent.
        if (Of("bulletin").FirstOrDefault() is { } bulletin)
        {
            Shot("news_bulletin", 8, new JsonObject { ["bulletin"] = Id(bulletin), ["variant"] = "short", ["voice"] = "news" }, 6, 18);
        }

        if (Of("field_report").FirstOrDefault() is { } report)
        {
            Shot("field_report", 8, new JsonObject { ["report"] = Id(report), ["voice"] = "news" }, 6, 16);
        }

        // Two people who mattered.
        var looks = Of("appearance").GroupBy(e => (string?)e["pawn"] ?? "").ToDictionary(g => g.Key, g => g.Last());
        foreach (var p in pawns.Where(p => (string?)p["role"] == "Protagonist").Concat(pawns.Where(p => (bool?)p["founder"] == true))
                     .DistinctBy(p => (string?)p["id"]).Where(p => looks.ContainsKey((string?)p["id"] ?? "")).Take(2))
        {
            var id = (string?)p["id"] ?? "";
            var deeds = entries.Where(e => (string?)e["type"] is "event" or "plot" && (e["pawns"] as JsonArray ?? []).Any(x => (string?)x == id) || (string?)e["protagonist"] == id)
                .Select(Id).Take(3).ToList();
            var caption = (bool?)p["founder"] == true ? $"One of the founders of {colony}" : "At the heart of one of the colony's stories";
            Shot("pawn_tribute", 7, new JsonObject
            {
                ["pawn"] = id, ["appearance"] = Id(looks[id]), ["events"] = Lines(deeds), ["caption"] = caption,
            }, 5, 10);
        }

        // The events that mattered most.
        var big = entries.Where(e => (string?)e["type"] == "event" && e["priority"] is not null && (string?)e["kind"] != "Founding").TakeLast(5).ToList();
        if (big.Count > 0)
        {
            var lines = big.TakeLast(2).Select(Text).ToList();
            Shot("event_timeline", Read(lines, 5), new JsonObject { ["events"] = Lines(big.Select(Id)), ["voice"] = "narrator", ["narration"] = Lines(lines) }, 6, 16);
        }

        // The ending, read aloud.
        var epilogue = (string?)sealedNode?["epilogue"]?["text"] ?? "";
        Shot("ending_card", Read([epilogue], 6), new JsonObject
        {
            ["card"] = card, ["epilogue"] = "sealed.epilogue", ["read_aloud"] = epilogue.Length > 0, ["voice"] = "narrator",
        }, 15, 45);

        var memorial = (sealedNode?["memorial"] as JsonArray ?? []).Select(n => (string?)n).OfType<string>().ToList();
        if (memorial.Count > 0)
        {
            Shot("memorial_roll", 5 + memorial.Count * 0.6, new JsonObject { ["pawns"] = Lines(memorial) }, 5, 12);
        }

        if (fell)
        {
            var last = Of("field_report").LastOrDefault();
            var slots = new JsonObject { ["voice"] = "news" };
            if (last is not null)
            {
                slots["report"] = Id(last);
            }

            Shot("last_bulletin", 9, slots, 6, 14);
        }

        Shot("credits", 5, new JsonObject { ["lines"] = Lines(["Made with Rim Chronicles"]) }, 3, 8);

        var title = $"{colony}: {(string?)header["card_title"] ?? ""}";
        return new JsonObject
        {
            ["manifest_version"] = 1, ["title"] = title, ["chronicle"] = "chronicle-export.json", ["format"] = "16:9", ["fps"] = 30,
            ["brand"] = "dispatch", ["duration_range"] = new JsonArray(60, 180), ["shots"] = shots,
        };
    }

    /// <summary>The shot list's length in seconds.</summary>
    public static double Seconds(JsonObject manifest) => (manifest["shots"] as JsonArray ?? []).Sum(s => (double?)s?["duration"] ?? 0);
}
