using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RimChronicles.Core.Video;

/// <summary>Where the card templates come from: the mod's <c>Video/Cards</c> folder (or a test's copy).</summary>
public sealed class CardKit
{
    /// <summary>Reads a file under <c>Video/Cards</c> by relative path ("ending.svg", "layers/stars.svg"); null if missing.</summary>
    public required Func<string, string?> Read { get; init; }

    /// <summary>Each font's bytes as base64, by file name ("anton.woff2"), embedded in every card.</summary>
    public IReadOnlyDictionary<string, string> Fonts { get; init; } = new Dictionary<string, string>();
}

/// <summary>
/// The package's finished cards (video plan V6): SVG files any browser, video editor or AI can use, filled from the
/// export. Templates and pictures live in <c>Video/Cards</c> as files with <c>{{slot}}</c> fields; this fills them, wraps
/// the text, assembles portraits from the pawn parts and picks each ending card's scene from <c>scenes.json</c>.
/// Colours of people and factions aren't in the chronicle yet (plan §7), so portraits use a default palette.
/// </summary>
public static class CardWriter
{
    public const int MaxPortraits = 8;
    public const int MaxReports = 6;

    public static IReadOnlyList<(string Name, string Svg)> All(JsonObject export, CardKit kit)
    {
        var cards = new List<(string, string)>();
        var header = export["header"]!.AsObject();
        var colony = (string?)header["colony"] ?? "";
        var card = (string?)header["card"] ?? VideoEndings.StorySoFar;
        var scene = Scene(kit, card);
        var style = Style(kit.Fonts);
        var founded = (string?)header["founded"]?["date"] ?? "";
        var ended = (string?)header["ended"]?["date"] ?? (string?)header["exported"]?["date"] ?? "";
        var sealedNode = export["sealed"] as JsonObject;
        var pawns = (export["pawns"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        string NameOf(string id) => (string?)pawns.FirstOrDefault(p => (string?)p["id"] == id)?["name"] ?? id;

        if (kit.Read("title.svg") is { } title)
        {
            cards.Add(("01-title.svg", Fill(title, new()
            {
                ["style"] = style, ["accent"] = scene.Accent, ["kicker"] = Esc("A RIM CHRONICLES STORY"),
                ["title"] = Esc(colony.ToUpperInvariant()), ["subtitle"] = Esc(founded.Length > 0 && ended.Length > 0 ? $"{founded} – {ended}" : founded),
                ["footer"] = Esc((string?)header["card_title"] ?? ""),
            })));
        }

        if (kit.Read("ending.svg") is { } ending)
        {
            var meaning = (string?)sealedNode?["ending"]?["meaning"] ?? EndingText.Meaning(card, colony, null, []);
            var epilogue = (string?)sealedNode?["epilogue"]?["text"] ?? "";
            if (epilogue == meaning)
            {
                epilogue = ""; // the stand-in epilogue is the meaning itself
            }

            var layers = string.Join("\n", scene.Layers.Select(l => kit.Read($"layers/{l}.svg") ?? "").Select(l => l.Replace("{{accent}}", scene.Accent, StringComparison.Ordinal)));
            cards.Add(($"02-ending-{card}.svg", Fill(ending, new()
            {
                ["style"] = style, ["sky_top"] = scene.Sky[0], ["sky_bottom"] = scene.Sky[1], ["accent"] = scene.Accent, ["scene"] = layers,
                ["kicker"] = Esc($"{colony} · {ended}".ToUpperInvariant()),
                ["title"] = Esc(((string?)header["card_title"] ?? card).ToUpperInvariant()),
                ["meaning"] = Spans(meaning, 960, 80, 44, 2),
                ["epilogue"] = Spans(epilogue, 300, 100, 40, 9),
            })));
        }

        var memorial = (sealedNode?["memorial"] as JsonArray ?? []).Select(n => (string?)n).OfType<string>().ToList();
        if (memorial.Count > 0 && kit.Read("memorial.svg") is { } memorialSvg)
        {
            var rows = memorial.Take(14).Select(id =>
            {
                var day = pawns.FirstOrDefault(p => (string?)p["id"] == id)?["died_day"];
                return day is null ? NameOf(id) : $"{NameOf(id)} · day {(int)day}";
            }).ToList();
            if (memorial.Count > 14)
            {
                rows.Add($"and {memorial.Count - 14} more");
            }

            cards.Add(("03-memorial.svg", Fill(memorialSvg, new()
            {
                ["style"] = style, ["kicker"] = Esc(colony.ToUpperInvariant()), ["names"] = Rows(rows, 960, 50),
            })));
        }

        if (kit.Read("pawn.svg") is { } pawnSvg)
        {
            var looks = (export["entries"] as JsonArray ?? []).OfType<JsonObject>().Where(e => (string?)e["type"] == "appearance")
                .GroupBy(e => (string?)e["pawn"] ?? "").ToDictionary(g => g.Key, g => g.Last());
            var notable = pawns.Where(p => (bool?)p["founder"] == true || (string?)p["role"] is "Protagonist" or "Leader" || memorial.Contains((string?)p["id"] ?? ""))
                .Where(p => looks.ContainsKey((string?)p["id"] ?? "")).Take(MaxPortraits).ToList();
            var n = 0;
            foreach (var p in notable)
            {
                var id = (string?)p["id"] ?? "";
                var dead = (bool?)p["dead"] == true;
                var lines = new List<string>();
                if ((bool?)p["founder"] == true)
                {
                    lines.Add($"One of the founders of {colony}.");
                }

                if ((string?)p["role"] == "Protagonist")
                {
                    lines.Add("At the heart of one of the colony's stories.");
                }

                if (dead && p["died_day"] is { } died)
                {
                    lines.Add($"Died on day {(int)died}.");
                }
                else if (sealedNode is not null && !dead)
                {
                    lines.Add("Lived to see the end.");
                }

                cards.Add(($"{10 + n:00}-pawn-{Slug((string?)p["name"] ?? id)}.svg", Fill(pawnSvg, new()
                {
                    ["style"] = style, ["accent"] = scene.Accent, ["figure"] = Figure(kit, looks[id], n, dead),
                    ["figure_filter"] = dead ? "opacity=\"0.7\"" : "",
                    ["kicker"] = Esc(((string?)p["role"] ?? "Colonist").ToUpperInvariant()),
                    ["title"] = Esc(((string?)p["name"] ?? id).ToUpperInvariant()),
                    ["lines"] = Rows(lines, 900, 52),
                })));
                n++;
            }
        }

        if (kit.Read("report.svg") is { } reportSvg)
        {
            var reports = (export["entries"] as JsonArray ?? []).OfType<JsonObject>().Where(e => (string?)e["type"] == "field_report").Take(MaxReports).ToList();
            var reporter = (string?)header["reporter"]?["name"] ?? "Our correspondent";
            var i = 0;
            foreach (var r in reports)
            {
                var outcome = (string?)r["outcome"] ?? "";
                var kicker = outcome switch
                {
                    "Hosted" => "FIELD REPORT · A GLOWING REVIEW",
                    "Refused" => "FIELD REPORT · A HOSTILE EDITORIAL",
                    _ => "FIELD REPORT · A NEGATIVE EDITORIAL",
                };
                var headline = outcome == "Refused" ? $"{colony} turned the press away" : $"{reporter} in {colony}";
                var moments = (r["moments"] as JsonArray ?? []).Select(m => (string?)m).OfType<string>().Take(6).ToList();
                cards.Add(($"{20 + i:00}-report-{(int?)r["start_day"] ?? (int?)r["day"] ?? i}.svg", Fill(reportSvg, new()
                {
                    ["style"] = style, ["accent"] = "#c8312b", ["outlet"] = Esc(((string?)r["outlet"] ?? "").ToUpperInvariant()),
                    ["dateline"] = Esc(r["start_day"] is { } s && (int)s >= 0 ? $"DAYS {(int)s}–{(int?)r["end_day"] ?? (int)s}" : $"DAY {(int?)r["day"] ?? 0}"),
                    ["kicker"] = Esc(kicker), ["title"] = Esc(headline.ToUpperInvariant()),
                    ["lines"] = Rows(moments.Select(m => "· " + m).ToList(), 80, 52),
                })));
                i++;
            }
        }

        if (kit.Read("credits.svg") is { } credits)
        {
            cards.Add(("99-credits.svg", Fill(credits, new()
            {
                ["style"] = style, ["kicker"] = Esc("MADE WITH"), ["title"] = Esc("RIM CHRONICLES"),
                ["lines"] = Rows(["More colonies' stories on Rim Chronicles News, on YouTube."], 960, 50),
            })));
        }

        return cards;
    }

    // ---- Scenes ----

    public sealed record SceneInfo(string[] Sky, string Accent, string[] Layers);

    public static SceneInfo Scene(CardKit kit, string card)
    {
        var fallback = new SceneInfo(["#05070c", "#142033"], "#e3b04b", ["skyline-lit"]);
        if (kit.Read("scenes.json") is not { } text)
        {
            return fallback;
        }

        var s = JsonNode.Parse(text)?["scenes"]?[card];
        if (s is null)
        {
            return fallback;
        }

        return new SceneInfo(
            (s["sky"] as JsonArray ?? []).Select(v => (string?)v ?? "#000").ToArray() is { Length: 2 } sky ? sky : fallback.Sky,
            (string?)s["accent"] ?? fallback.Accent,
            (s["layers"] as JsonArray ?? []).Select(v => (string?)v).OfType<string>().ToArray());
    }

    // ---- Portraits ----

    private static readonly string[] Skins = ["#e8c1a0", "#c89670", "#a8704c", "#f0d0b4", "#7a4e34", "#d9a882"];
    private static readonly string[] Hairs = ["#2b2420", "#6b4a2a", "#c0582e", "#1c1612", "#8e8a86", "#e8e2d0"];
    private static readonly string[][] Clothes = [["#5d6b52", "#46523e"], ["#6a5a42", "#4e4230"], ["#4a5a6e", "#384658"], ["#7a5a3a", "#5e4430"]];

    /// <summary>A pawn drawn from the pawn parts, in the default palette for <paramref name="index"/> (or the look's own
    /// colours, once the chronicle has them).</summary>
    public static string Figure(CardKit kit, JsonObject look, int index, bool dead)
    {
        string Part(string name) => kit.Read($"pawn/{name}.svg")?.Trim() ?? "";
        var hairStyle = (string?)look["hair_style"] ?? "short";
        var apparel = (string?)look["apparel"] ?? "tunic";
        var gear = (string?)look["gear"] ?? "none";
        var hair = (string?)look["hair"] ?? Hairs[index * 5 % Hairs.Length];
        var colours = look["apparel_colours"] as JsonArray;
        var c0 = (string?)colours?[0] ?? Clothes[index % Clothes.Length][0];
        var c1 = (string?)colours?.ElementAtOrDefault(1) ?? Clothes[index % Clothes.Length][1];
        var slots = new Dictionary<string, string>
        {
            ["skin"] = (string?)look["skin"] ?? Skins[index % Skins.Length], ["hair"] = hair, ["hair_dark"] = Shade(hair, 0.85),
            ["c0"] = c0, ["c1"] = c1, ["c1_dark"] = Shade(c1, 0.7), ["c1_light"] = Shade(c1, 1.35), ["accent"] = (string?)look["accent"] ?? "#e3b04b",
        };
        var parts = new StringBuilder();
        parts.Append(Part("shadow"));
        parts.Append(Part($"body-{apparel}") is { Length: > 0 } body ? body : Part("body-tunic"));
        parts.Append(Part($"hair-back-{hairStyle}"));
        parts.Append(Part("head"));
        if ((bool?)look["beard"] == true)
        {
            parts.Append(Part("beard"));
        }

        parts.Append(Part($"hair-front-{hairStyle}") is { Length: > 0 } front || hairStyle == "bald" ? Part($"hair-front-{hairStyle}") : Part("hair-front-short"));
        parts.Append(Part(dead ? "eyes-dead" : "eyes"));
        parts.Append(Part($"gear-{gear}"));
        return Fill(parts.ToString(), slots);
    }

    /// <summary>A colour made lighter or darker by <paramref name="k"/>, as the demo's pawn does.</summary>
    public static string Shade(string hex, double k)
    {
        var n = int.Parse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        int Ch(int v) => Math.Clamp((int)Math.Round(v * k), 0, 255);
        return $"#{Ch(n >> 16):x2}{Ch((n >> 8) & 255):x2}{Ch(n & 255):x2}";
    }

    // ---- Text ----

    /// <summary>Wraps text into lines of at most <paramref name="maxChars"/> characters, by words; a blank line between
    /// paragraphs. Long words are kept whole.</summary>
    public static IReadOnlyList<string> Wrap(string text, int maxChars)
    {
        var lines = new List<string>();
        var paragraphs = text.Replace("\r", "", StringComparison.Ordinal).Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var paragraph in paragraphs)
        {
            if (lines.Count > 0)
            {
                lines.Add("");
            }

            var line = new StringBuilder();
            foreach (var word in paragraph.Split((char[])[' ', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > maxChars)
                {
                    lines.Add(line.ToString());
                    line.Clear();
                }

                line.Append(line.Length > 0 ? " " : "").Append(word);
            }

            if (line.Length > 0)
            {
                lines.Add(line.ToString());
            }
        }

        return lines;
    }

    /// <summary>Wrapped text as SVG tspans from <paramref name="x"/>, at most <paramref name="maxLines"/> lines (the last
    /// ending in an ellipsis if cut).</summary>
    public static string Spans(string text, int x, int maxChars, int lineHeight, int maxLines)
    {
        var lines = Wrap(text, maxChars).ToList();
        if (lines.Count > maxLines)
        {
            lines = lines.Take(maxLines).ToList();
            while (lines.Count > 1 && lines[^1].Length == 0)
            {
                lines.RemoveAt(lines.Count - 1); // never end on a blank line
            }

            lines[^1] = lines[^1].TrimEnd('.', ',', ';') + "…";
        }

        return Rows(lines, x, lineHeight);
    }

    public static string Rows(IReadOnlyList<string> lines, int x, int lineHeight) =>
        // A blank line holds a no-break space: an empty tspan's dy is dropped, and the paragraphs would run together.
        string.Concat(lines.Select((l, i) => $"<tspan x=\"{x}\" dy=\"{(i == 0 ? 0 : lineHeight)}\">{(l.Length == 0 ? "\u00a0" : Esc(l))}</tspan>"));

    public static string Esc(string text) => WebUtility.HtmlEncode(text);

    public static string Fill(string template, Dictionary<string, string> slots)
    {
        foreach (var (key, value) in slots)
        {
            template = template.Replace("{{" + key + "}}", value, StringComparison.Ordinal);
        }

        return template;
    }

    private static string Style(IReadOnlyDictionary<string, string> fonts)
    {
        var css = new StringBuilder();
        void Face(string family, string file, string weight)
        {
            if (fonts.TryGetValue(file, out var b64))
            {
                css.Append(CultureInfo.InvariantCulture, $"@font-face{{font-family:'{family}';font-weight:{weight};src:url(data:font/woff2;base64,{b64}) format('woff2');}}");
            }
        }

        Face("Anton", "anton.woff2", "400");
        Face("Fira Sans", "fira-sans.woff2", "400");
        Face("Fira Sans", "fira-sans-bold.woff2", "700");
        Face("Anonymous Pro", "anonymous-pro.woff2", "400");
        return css.ToString();
    }

    private static string Slug(string name)
    {
        var s = new string(name.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        while (s.Contains("--", StringComparison.Ordinal))
        {
            s = s.Replace("--", "-", StringComparison.Ordinal);
        }

        return s.Length == 0 ? "pawn" : s;
    }
}
