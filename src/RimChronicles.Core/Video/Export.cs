using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RimChronicles.Core.Video;

/// <summary>Plain lines for the endings the mod writes no epilogue for (vanilla's, and the story so far): the card's
/// meaning, and the stand-in epilogue in <c>sealed.json</c>.</summary>
public static class EndingText
{
    /// <summary>The text with its first letter in upper case, for a sentence that opens with a name such as
    /// "the Hollow Choir".</summary>
    public static string UpperFirst(string text) =>
        text.Length > 0 && char.IsLower(text[0]) ? char.ToUpperInvariant(text[0]) + text[1..] : text;

    /// <summary>One or two sentences on what happened. <paramref name="pawn"/> is the colonist at its centre, if any;
    /// <paramref name="standing"/> the powers still standing, by name.</summary>
    public static string Meaning(string card, string colony, string? pawn, IReadOnlyList<string> standing)
    {
        var still = standing.Count switch
        {
            0 => "",
            1 => $" {standing[0]} still stood when they left.",
            _ => $" {standing[0]} and {standing[1]} still stood when they left.",
        };
        return card switch
        {
            VideoEndings.ShipLaunch => $"The people of {colony} launched their ship and left the rim.{still}",
            VideoEndings.RoyalAscent => $"The people of {colony} took the Royal Ascent and left the rim on an Imperial shuttle.{still}",
            VideoEndings.Archonexus => $"The people of {colony} invoked the Archonexus, and the world changed around them.{still}",
            VideoEndings.VoidEmbraced => $"{pawn ?? "A colonist"} embraced the void.{still.Replace("when they left", "", StringComparison.Ordinal)}".Replace(" .", ".", StringComparison.Ordinal),
            VideoEndings.VoidDisrupted => $"{pawn ?? "A colonist"} broke the void's link, and the dark retreated from {colony}.",
            VideoEndings.Cerebrex => $"{pawn ?? "A colonist"} brought the Cerebrex core down, and the mechanoids fell quiet.",
            VideoEndings.StorySoFar => $"The story of {colony} goes on.",
            _ => "",
        };
    }
}

/// <summary>Writes <c>sealed.json</c> (sealed schema v1) from a book's <see cref="GameEnd"/>.</summary>
public static class SealedFile
{
    public static string FileName(int book) => book <= 1 ? "sealed.json" : $"sealed-book-{book}.json";

    public static JsonObject Build(GameEnd end, string date, string meaning, IReadOnlyList<string> roster, IReadOnlyList<string> memorial)
    {
        var ending = new JsonObject { ["id"] = end.Card, ["title"] = end.CardTitle, ["dev"] = end.Dev };
        void Opt(string key, string value)
        {
            if (value.Length > 0)
            {
                ending[key] = value;
            }
        }

        Opt("meaning", meaning);
        Opt("mod_ending", end.ModEnding);
        Opt("rival", end.Rival);
        Opt("survivor", end.Survivor);
        if (end.PowersStanding.Count > 0)
        {
            ending["powers_standing"] = Strings(end.PowersStanding);
        }

        Opt("pawn", end.Pawn);
        Opt("cerebrex", end.Cerebrex);
        if (end.LastPawns.Count > 0)
        {
            ending["last_pawns"] = Strings(end.LastPawns);
            ending["fates"] = new JsonArray(end.Fates.Select(f =>
            {
                var o = new JsonObject { ["pawn"] = f.Pawn, ["fate"] = f.Fate.ToString().ToLowerInvariant() };
                var by = f.ByNemesis && f.Nemesis.Length > 0 ? f.Nemesis : f.Faction;
                if (by.Length > 0)
                {
                    o["by"] = by;
                }

                if (f.Cause != RimCause.Unknown)
                {
                    o["cause"] = f.Cause.ToString().ToLowerInvariant();
                }

                return (JsonNode)o;
            }).ToArray());
        }

        Opt("faction", end.Faction);
        Opt("nemesis", end.Nemesis);
        if (end.Converted)
        {
            ending["converted"] = true;
        }

        Opt("cause", end.Cause);

        var epilogue = new JsonObject
        {
            ["text"] = end.EpilogueText.Length > 0 ? end.EpilogueText : meaning.Length > 0 ? meaning : end.CardTitle,
            ["source"] = end.EpilogueSource == "model" ? "model" : "template",
        };
        if (end.EpiloguePrompt.Length > 0)
        {
            epilogue["prompt"] = end.EpiloguePrompt;
        }

        return new JsonObject
        {
            ["sealed_version"] = 1, ["book"] = end.Book, ["tick"] = end.Tick, ["day"] = end.Day, ["date"] = date,
            ["ending"] = ending, ["roster"] = Strings(roster), ["memorial"] = Strings(memorial), ["epilogue"] = epilogue,
            ["afterword_from_tick"] = end.Tick,
        };
    }

    internal static JsonArray Strings(IEnumerable<string> items) => new(items.Select(i => (JsonNode?)JsonValue.Create(i)).ToArray());
}

/// <summary>What the export needs that isn't in the chronicle's lines, from the game at the moment of export.</summary>
public sealed record ExportContext
{
    public required string Colony { get; init; }
    public required string ColonyId { get; init; }
    public required string Card { get; init; }
    public required string CardTitle { get; init; }
    public bool Dev { get; init; }
    public required (int Day, string Date) Founded { get; init; }
    public (int Day, string Date)? Ended { get; init; }
    public required (int Day, string Date) Exported { get; init; }
    public string ReporterPawn { get; init; } = "";
    public required string ReporterName { get; init; }
    public string ReporterPronoun { get; init; } = "she";
    public required string Outlet { get; init; }
    public int Books { get; init; } = 1;
    public int RosterFinal { get; init; }
    public string ModVersion { get; init; } = "";
    public IReadOnlyList<string> Dlc { get; init; } = [];

    /// <summary>The current book's sealed.json, or null for the story so far.</summary>
    public JsonObject? Sealed { get; init; }

    /// <summary>Earlier books' sealed.json, oldest first.</summary>
    public IReadOnlyList<JsonObject> EarlierBooks { get; init; } = [];

    /// <summary>Entries after this tick are afterword (R3); -1 when there's none.</summary>
    public int AfterwordFromTick { get; init; } = -1;
}

/// <summary>
/// Builds <c>chronicle-export.json</c> (export schema v1, video plan V5): the chronicle's main timeline condensed for
/// an AI or the video pack. Pure: the game reads the lines and the context, this turns them into the file.
/// </summary>
public static class ChronicleExport
{
    /// <summary>Above this many entries the export condenses: low-priority events become one summary per quadrum.</summary>
    public const int MaxEntries = 1200;

    public static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static JsonObject Build(IEnumerable<string> lines, ExportContext c)
    {
        var all = new List<JsonObject>();
        var chronicleVersion = 1;
        var partial = false;
        foreach (var line in lines)
        {
            JsonObject? o;
            try
            {
                o = JsonNode.Parse(line) as JsonObject;
            }
            catch (JsonException)
            {
                continue;
            }

            if (o is null)
            {
                continue;
            }

            var type = (string?)o["type"];
            if (type == "chronicle")
            {
                chronicleVersion = (int?)o["chronicle_version"] ?? 1;
                partial |= ((int?)o["started_tick"] ?? 0) > 0;
                continue;
            }

            if (type == "book" && (string?)o["kind"] == "Joined")
            {
                partial = true;
            }

            all.Add(o);
        }

        var factions = new Dictionary<string, JsonObject>();
        var pawns = new Dictionary<string, JsonObject>();
        var entries = new List<JsonObject>();
        var afterword = new List<JsonObject>();
        var deadDay = new Dictionary<string, int>();
        JsonObject? home = null;
        var places = new Dictionary<string, JsonObject>();
        foreach (var o in all)
        {
            var type = (string?)o["type"];
            var tick = (int?)o["tick"] ?? 0;
            if (type == "world")
            {
                home = new JsonObject();
                foreach (var key in new[] { "biome", "hills", "coastal", "feature", "temperature" })
                {
                    if (o[key] is { } v)
                    {
                        home[key] = v.DeepClone();
                    }
                }

                continue;
            }

            if (type == "place")
            {
                Place(places, o);
                continue;
            }
            if (type == "faction")
            {
                var f = new JsonObject { ["id"] = (string?)o["faction"], ["name"] = (string?)o["name"], ["kind"] = (string?)o["kind"] };
                if (o["power"] is { } power)
                {
                    f["power"] = power.DeepClone();
                }

                f["colours"] = o["colours"]?.DeepClone() ?? new JsonArray();
                factions[(string)f["id"]!] = f;
                continue;
            }

            if (type == "pawn")
            {
                var id = (string?)o["pawn"] ?? "";
                var p = pawns.TryGetValue(id, out var existing) ? existing : new JsonObject { ["id"] = id };
                foreach (var key in new[] { "name", "full_name", "pronoun", "age", "traits", "backstory", "role", "title", "founder" })
                {
                    if (o[key] is { } v)
                    {
                        p[key] = v.DeepClone();
                    }
                }

                pawns[id] = p;
                continue;
            }

            if (type == "book")
            {
                continue;
            }

            if (type == "event" && (string?)o["kind"] == "Death" && o["pawns"] is JsonArray dead)
            {
                foreach (var d in dead)
                {
                    deadDay[(string)d!] = (int?)o["day"] ?? 0;
                }
            }

            (c.AfterwordFromTick >= 0 && tick > c.AfterwordFromTick ? afterword : entries).Add(o);
        }

        foreach (var (id, day) in deadDay)
        {
            if (pawns.TryGetValue(id, out var p))
            {
                p["dead"] = true;
                p["died_day"] = day;
            }
        }

        var condensed = entries.Count > MaxEntries;
        if (condensed)
        {
            entries = Condense(entries);
        }

        var header = new JsonObject
        {
            ["colony"] = c.Colony, ["colony_id"] = c.ColonyId,
            ["founded"] = When(c.Founded),
        };
        if (c.Ended is { } ended)
        {
            header["ended"] = When(ended);
        }

        header["exported"] = When(c.Exported);
        header["card"] = c.Card;
        header["card_title"] = c.CardTitle;
        header["dev"] = c.Dev;
        header["brand"] = "dispatch";
        var reporter = new JsonObject { ["name"] = c.ReporterName, ["pronoun"] = c.ReporterPronoun, ["outlet"] = c.Outlet, ["title"] = "Correspondent" };
        if (c.ReporterPawn.Length > 0)
        {
            reporter["pawn"] = c.ReporterPawn;
        }

        header["reporter"] = reporter;
        header["partial"] = partial;
        header["books"] = c.Books;
        header["roster_final"] = c.RosterFinal;
        header["condensed"] = condensed;
        header["mod_version"] = c.ModVersion;
        header["dlc"] = SealedFile.Strings(c.Dlc);

        return new JsonObject
        {
            ["export_version"] = 1,
            ["chronicle_version"] = chronicleVersion,
            ["header"] = header,
            ["factions"] = new JsonArray(factions.Values.Select(f => (JsonNode)f).ToArray()),
            ["pawns"] = new JsonArray(pawns.Values.Select(p => (JsonNode)p).ToArray()),
            ["entries"] = new JsonArray(entries.Select(e => (JsonNode)e.DeepClone()).ToArray()),
            ["world"] = new JsonObject { ["home"] = home, ["places"] = new JsonArray(places.Values.Select(p => (JsonNode)p).ToArray()) },
            ["sealed"] = c.Sealed?.DeepClone(),
            ["earlier_books"] = new JsonArray(c.EarlierBooks.Select(b => (JsonNode)b.DeepClone()).ToArray()),
            ["afterword"] = new JsonArray(afterword.Select(e => (JsonNode)e.DeepClone()).ToArray()),
        };
    }

    private static JsonObject When((int Day, string Date) w) => new() { ["day"] = w.Day, ["date"] = w.Date };

    /// <summary>Keeps every entry but low-priority events, which become one summary entry per quadrum (15 days).</summary>
    /// <summary>Folds a <c>place</c> entry into the map's places: the latest name, owner, kind and bearing, the day it
    /// was first seen, every change of owner (<c>owners</c>, oldest first) and the day it was gone, if it was.</summary>
    private static void Place(Dictionary<string, JsonObject> places, JsonObject o)
    {
        var id = (string?)o["place"] ?? "";
        var day = (int?)o["day"] ?? 0;
        if (!places.TryGetValue(id, out var p))
        {
            p = new JsonObject { ["id"] = id, ["first_day"] = day, ["owners"] = new JsonArray() };
            places[id] = p;
        }

        if ((bool?)o["gone"] == true)
        {
            p["gone_day"] = day;
            return;
        }

        p.Remove("gone_day");
        foreach (var key in new[] { "name", "kind", "heading", "distance" })
        {
            if (o[key] is { } v)
            {
                p[key] = v.DeepClone();
            }
        }

        var faction = (string?)o["faction"] ?? "";
        var owners = p["owners"]!.AsArray();
        if (owners.LastOrDefault()?["faction"]?.GetValue<string>() != faction)
        {
            owners.Add(new JsonObject { ["faction"] = faction, ["day"] = day });
        }

        p["faction"] = faction;
    }

    private static List<JsonObject> Condense(List<JsonObject> entries)
    {
        var kept = new List<JsonObject>();
        var dropped = new SortedDictionary<int, List<string>>();
        foreach (var e in entries)
        {
            if ((string?)e["type"] == "event" && e["priority"] is null)
            {
                var q = ((int?)e["day"] ?? 0) / 15;
                if (!dropped.TryGetValue(q, out var list))
                {
                    dropped[q] = list = [];
                }

                list.Add((string?)e["text"] ?? "");
                continue;
            }

            kept.Add(e);
        }

        var n = 0;
        foreach (var (q, texts) in dropped)
        {
            var text = texts.Count <= 3 ? string.Join(" ", texts) : $"{string.Join(" ", texts.Take(3))} And {texts.Count - 3} more.";
            kept.Add(new JsonObject { ["type"] = "summary", ["id"] = $"summary-{++n:0000}", ["day"] = q * 15, ["quadrum"] = q, ["text"] = text });
        }

        return kept.OrderBy(e => (int?)e["day"] ?? 0).ToList();
    }
}
