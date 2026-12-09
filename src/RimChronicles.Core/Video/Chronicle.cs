using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using RimChronicles.Core.News;
using RimChronicles.Core.Persistence;
using RimChronicles.Core.Plots;

namespace RimChronicles.Core.Video;

/// <summary>A pawn's look as the video templates draw it (chronicle schema, <c>appearance</c>): the game's defs mapped
/// to the drawn styles by <see cref="Looks"/>. Colours come later (an open question: they're Unity types in 1.7).</summary>
public sealed record ChronicleLook(string HairStyle, bool Beard, string Apparel, string Gear, string Body);

/// <summary>A pawn as the chronicle knows them (<c>pawn</c> entries), with their look.</summary>
public sealed record ChroniclePawn
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string FullName { get; init; } = "";
    public string Pronoun { get; init; } = "they";
    public int Age { get; init; }
    public IReadOnlyList<string> Traits { get; init; } = [];
    public string Backstory { get; init; } = "";

    /// <summary>Leader, Protagonist, Nemesis, Reporter or Colonist.</summary>
    public string Role { get; init; } = "Colonist";

    public string Faction { get; init; } = "";
    public string Title { get; init; } = "";
    public ChronicleLook? Look { get; init; }
}

public sealed record ChronicleFaction(string Id, string Name, string Kind, string? Power, IReadOnlyList<string> Colours);

/// <summary>The colony's home tile, as plain values from the world grid (the video's map, plan V12b): biome and hills
/// by label, whether it's on the coast, the named feature it lies in (a mountain range, a sea) and its mean temperature.</summary>
public sealed record ChronicleHome(string Biome, string Hills, bool Coastal, string Feature, int Temperature);

/// <summary>A settlement on the video's map, placed from the colony: <paramref name="Heading"/> in degrees clockwise
/// from north, <paramref name="Distance"/> in world tiles. <paramref name="Kind"/> is <c>capital</c> or <c>town</c>;
/// <paramref name="Faction"/> the owner's <c>faction-*</c> id.</summary>
public sealed record ChroniclePlace(string Id, string Name, string Faction, string Kind, int Heading, int Distance);

public sealed record ChroniclePlot(string Id, string Template, string? Protagonist, IReadOnlyList<StoryEntry> Story);

/// <summary>What the game knows today, read on the main thread for <see cref="ChronicleLog.Daily"/>. Plain data.</summary>
public sealed record ChronicleWorld
{
    public int Tick { get; init; }
    public int Day { get; init; }
    public string Colony { get; init; } = "";
    public int Population { get; init; }
    public int Wealth { get; init; }

    /// <summary>The free colonists.</summary>
    public IReadOnlyList<ChroniclePawn> Colonists { get; init; } = [];

    /// <summary>Other pawns the story names: the reporter, nemeses.</summary>
    public IReadOnlyList<ChroniclePawn> Others { get; init; } = [];

    public IReadOnlyList<ChronicleFaction> Factions { get; init; } = [];

    /// <summary>The colony's home tile; null when there's no home map.</summary>
    public ChronicleHome? Home { get; init; }

    /// <summary>The powers' settlements; null when they weren't read (a place missing from a list is gone).</summary>
    public IReadOnlyList<ChroniclePlace>? Places { get; init; }
    public IReadOnlyList<ChroniclePlot> Plots { get; init; } = [];
    public IReadOnlyList<NewsEvent> News { get; init; } = [];
    public IReadOnlyList<Bulletin> Bulletins { get; init; } = [];
    public IReadOnlyList<FieldReport> FieldReports { get; init; } = [];
    public IReadOnlyList<DirectorDecision> Decisions { get; init; } = [];

    /// <summary>The reporter's pawn id, and their outlet and persona, for bulletin entries.</summary>
    public string ReporterPawn { get; init; } = "";
    public string ReporterName { get; init; } = "";
    public string Outlet { get; init; } = "";
    public string Persona { get; init; } = "";
}

/// <summary>
/// The chronicle's bookkeeping (video plan V4) and the one place its JSON lines are made (chronicle-entry schema v1).
/// <see cref="Daily"/> turns what the game knows into the entries not written yet, using a watermark: every source
/// keeps its items in day order, so only items from <see cref="SyncedDay"/> on can be new, and keys de-duplicate within
/// that window. Saved with the game, so a reload rewinds it with the timeline.
/// </summary>
public sealed class ChronicleLog : IArchivable
{
    public const int Version = 1;

    /// <summary>Colony samples for the chart: every quadrum.</summary>
    public const int SampleDays = 15;

    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The colony's folder name, fixed at the first entry ("ashford-3f9a").</summary>
    public string ColonyId = "";

    /// <summary>The tick the chronicle began; -1 until the header is written.</summary>
    public int StartedTick = -1;

    public int NextId = 1;

    /// <summary>The last day <see cref="Daily"/> ran for; -1 before the first.</summary>
    public int SyncedDay = -1;

    /// <summary>"day|key" for items written on <see cref="SyncedDay"/> and the day before.</summary>
    public List<string> Seen = [];

    /// <summary>Pawn ids with a <c>pawn</c> entry, and "id|look" for their last written look.</summary>
    public List<string> KnownPawns = [];
    public List<string> KnownLooks = [];
    public List<string> KnownFactions = [];

    /// <summary>The home tile last written (its hash), and each place as "id|faction|kind".</summary>
    public string KnownHome = "";
    public List<string> KnownPlaces = [];
    public int LastSampleDay = -1;

    public bool Started => StartedTick >= 0;

    /// <summary>A folder-safe id from the colony's name and a random suffix.</summary>
    public static string MakeColonyId(string colony, Random random)
    {
        var slug = new string(colony.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        while (slug.Contains("--", StringComparison.Ordinal))
        {
            slug = slug.Replace("--", "-", StringComparison.Ordinal);
        }

        return $"{(slug.Length == 0 ? "colony" : slug[..Math.Min(slug.Length, 32)].Trim('-'))}-{random.Next(0x10000):x4}";
    }

    // ---- Lines ----

    /// <summary>The first line, and a <c>Joined</c> book entry when the mod joined a running game.</summary>
    public IReadOnlyList<string> Begin(string colonyId, string colony, int tick, int day, string modVersion, IReadOnlyList<string> dlc, string storyteller)
    {
        ColonyId = colonyId;
        StartedTick = tick;
        var lines = new List<string>
        {
            Line(new JsonObject
            {
                ["type"] = "chronicle", ["chronicle_version"] = Version, ["colony_id"] = colonyId, ["colony"] = colony,
                ["started_tick"] = tick, ["mod_version"] = modVersion, ["dlc"] = Array(dlc), ["storyteller"] = storyteller,
            }),
        };
        if (day > 0)
        {
            lines.Add(Book(tick, day, "Joined", "", $"The chronicle began on day {day}, when Rim Chronicles joined the game."));
        }

        return lines;
    }

    public string Event(int tick, int day, string kind, string letter, string text, IReadOnlyList<string>? pawns = null,
        IReadOnlyList<string>? factions = null, bool priority = false, bool dev = false)
    {
        var o = Base("event", "event", tick, day, dev);
        o["kind"] = kind;
        o["letter"] = letter;
        o["text"] = Plain(text);
        AddIds(o, "pawns", pawns);
        AddIds(o, "factions", factions);
        if (priority)
        {
            o["priority"] = true;
        }

        return Line(o);
    }

    public string Book(int tick, int day, string kind, string ending, string text, bool dev = false)
    {
        var o = Base("book", "book", tick, day, dev);
        o["kind"] = kind;
        if (ending.Length > 0)
        {
            o["ending"] = ending;
        }

        o["text"] = text;
        return Line(o);
    }

    /// <summary>A <c>pawn</c> entry, and an <c>appearance</c> entry when the look changed or <paramref name="lookReason"/>
    /// asks for one anyway (founding, death, becoming a protagonist).</summary>
    public IReadOnlyList<string> Pawn(int tick, int day, ChroniclePawn p, string? lookReason = null)
    {
        var lines = new List<string>();
        if (!KnownPawns.Contains(p.Id))
        {
            KnownPawns.Add(p.Id);
            var o = Base("pawn", "who", tick, day, false);
            o["pawn"] = p.Id;
            o["name"] = p.Name;
            Optional(o, "full_name", p.FullName);
            o["pronoun"] = p.Pronoun;
            if (p.Age > 0)
            {
                o["age"] = p.Age;
            }

            if (p.Traits.Count > 0)
            {
                o["traits"] = Array(p.Traits);
            }

            Optional(o, "backstory", p.Backstory);
            o["role"] = p.Role;
            Optional(o, "faction", p.Faction);
            Optional(o, "title", p.Title);
            if (p.Role == "Founder" || lookReason == "founding")
            {
                o["founder"] = true;
            }

            lines.Add(Line(o));
        }

        if (p.Look is { } look)
        {
            var key = $"{p.Id}|{look}";
            if (lookReason is not null || !KnownLooks.Contains(key))
            {
                KnownLooks.RemoveAll(k => k.StartsWith(p.Id + "|", StringComparison.Ordinal));
                KnownLooks.Add(key);
                var o = Base("appearance", "look", tick, day, false);
                o["pawn"] = p.Id;
                o["hair_style"] = look.HairStyle;
                o["beard"] = look.Beard;
                o["apparel"] = look.Apparel;
                o["gear"] = look.Gear;
                o["body"] = look.Body;
                lines.Add(Line(o));
            }
        }

        return lines;
    }

    /// <summary>Everything new since the last sync: factions, people and looks, plot letters, director decisions, power
    /// news, bulletins, field reports, and a colony sample each quadrum.</summary>
    public IReadOnlyList<string> Daily(ChronicleWorld w)
    {
        var lines = new List<string>();
        var from = SyncedDay < 0 ? int.MinValue : SyncedDay;
        bool Fresh(int day, string key)
        {
            if (day < from)
            {
                return false;
            }

            var k = $"{day}|{key}";
            if (Seen.Contains(k))
            {
                return false;
            }

            Seen.Add(k);
            return true;
        }

        foreach (var f in w.Factions.Where(f => !KnownFactions.Contains(f.Id)))
        {
            KnownFactions.Add(f.Id);
            var o = Base("faction", "faction", w.Tick, w.Day, false);
            o["faction"] = f.Id;
            o["name"] = f.Name;
            o["kind"] = f.Kind;
            Optional(o, "power", f.Power ?? "");
            if (f.Colours.Count > 0)
            {
                o["colours"] = Array(f.Colours);
            }

            lines.Add(Line(o));
        }

        if (w.Home is { } home && Hash(home.ToString()) is var homeKey && homeKey != KnownHome)
        {
            KnownHome = homeKey;
            var o = Base("world", "world", w.Tick, w.Day, false);
            o["biome"] = home.Biome;
            o["hills"] = home.Hills;
            o["coastal"] = home.Coastal;
            Optional(o, "feature", home.Feature);
            o["temperature"] = home.Temperature;
            lines.Add(Line(o));
        }

        if (w.Places is { } places)
        {
            var now = places.Select(p => $"{p.Id}|{p.Faction}|{p.Kind}").ToList();
            foreach (var p in places.Where(p => !KnownPlaces.Contains($"{p.Id}|{p.Faction}|{p.Kind}")))
            {
                var o = Base("place", "place", w.Tick, w.Day, false);
                o["place"] = p.Id;
                o["name"] = p.Name;
                o["faction"] = p.Faction;
                o["kind"] = p.Kind;
                o["heading"] = p.Heading;
                o["distance"] = p.Distance;
                lines.Add(Line(o));
            }

            var ids = places.Select(p => p.Id).ToHashSet();
            foreach (var gone in KnownPlaces.Select(k => k[..k.IndexOf('|')]).Distinct().Where(id => !ids.Contains(id)))
            {
                var o = Base("place", "place", w.Tick, w.Day, false);
                o["place"] = gone;
                o["gone"] = true;
                lines.Add(Line(o));
            }

            KnownPlaces = now;
        }

        var founding = SyncedDay < 0 && w.Day == 0;
        foreach (var p in w.Colonists)
        {
            var isNew = !KnownPawns.Contains(p.Id);
            lines.AddRange(Pawn(w.Tick, w.Day, founding ? p with { Role = p.Role == "Colonist" ? "Founder" : p.Role } : p, founding ? "founding" : null));
            if (isNew && !founding && SyncedDay >= 0)
            {
                lines.Add(Event(w.Tick, w.Day, "Joined", "positive", $"{p.Name} joined {w.Colony}.", [p.Id]));
            }
        }

        if (founding && w.Colonists.Count > 0)
        {
            lines.Add(Event(w.Tick, w.Day, "Founding", "positive", $"{Names(w.Colonists.Select(p => p.Name).ToList())} founded {w.Colony}.",
                w.Colonists.Select(p => p.Id).ToList(), priority: true));
        }

        foreach (var p in w.Others)
        {
            lines.AddRange(Pawn(w.Tick, w.Day, p));
        }

        foreach (var plot in w.Plots)
        {
            foreach (var s in plot.Story.Where(s => Fresh(s.Day, $"plot|{plot.Id}|{Hash(s.Label + "\n" + s.Text)}")))
            {
                var o = Base("plot", "event", w.Tick, s.Day, false);
                o["plot"] = plot.Id;
                o["kind"] = s.Answer ? "Answer" : "Beat";
                Optional(o, "beat", s.Label);
                o["text"] = Plain(s.Text);
                Optional(o, "protagonist", plot.Protagonist ?? "");
                lines.Add(Line(o));
            }
        }

        foreach (var d in w.Decisions.Where(d => Fresh(d.Day, $"director|{d.PlotId}|{d.Choice}|{Hash(d.Reason)}")))
        {
            var o = Base("director", "director", w.Tick, d.Day, false);
            o["plot"] = d.PlotId;
            if (d.Options.Length > 0)
            {
                o["options"] = Array(d.Options.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            }

            o["choice"] = d.Choice;
            Optional(o, "reason", d.Reason);
            o["model"] = d.Source is "Model" or "ModelRetry" ? "model" : "template";
            lines.Add(Line(o));
        }

        foreach (var n in w.News.Where(n => Fresh(n.Day, $"news|{Hash(n.Text)}")))
        {
            var power = PowerOf(n.Kind);
            var o = Base(power is null ? "event" : "power", "event", w.Tick, n.Day, false);
            if (power is not null)
            {
                o["power"] = power;
            }

            o["kind"] = n.Kind;
            o["letter"] = "neutral";
            o["text"] = Sentence(Plain(n.Text));
            lines.Add(Line(o));
        }

        foreach (var b in w.Bulletins.Where(b => b.Delivered && Fresh(b.DeliveredDay, $"bulletin|{Hash(b.Text)}")))
        {
            var o = Base("bulletin", "bulletin", w.Tick, b.DeliveredDay, false);
            o["outlet"] = w.Outlet;
            if (w.ReporterPawn.Length > 0)
            {
                o["reporter"] = w.ReporterPawn;
            }

            o["reporter_name"] = w.ReporterName;
            Optional(o, "persona", w.Persona);
            var narration = Sentences(b.Text);
            o["headline"] = b.NewsCovered.FirstOrDefault() is { Length: > 0 } covered ? Sentence(covered) : narration.FirstOrDefault() ?? "";
            if (b.NewsCovered.Count > 1)
            {
                o["ticker"] = Array(b.NewsCovered.Skip(1).Select(Sentence).ToList());
            }

            o["narration"] = Array(narration);
            o["source"] = b.Source is "Model" or "ModelRetry" ? "model" : "template";
            lines.Add(Line(o));
        }

        foreach (var r in w.FieldReports.Where(r => r.Outcome is not (HostingOutcome.Pending or HostingOutcome.Void)))
        {
            var day = Math.Max(r.OfferDay, Math.Max(r.StartDay, r.EndDay));
            if (!Fresh(day, $"report|{r.OfferDay}|{r.Reporter}"))
            {
                continue;
            }

            var o = Base("field_report", "report", w.Tick, day, false);
            o["reporter"] = w.ReporterPawn.Length > 0 ? w.ReporterPawn : "pawn-0";
            o["outlet"] = r.Outlet;
            o["outcome"] = r.Outcome.ToString();
            o["offer_day"] = r.OfferDay;
            o["start_day"] = r.StartDay;
            o["end_day"] = r.EndDay;
            o["moments"] = Array(r.Moments);
            lines.Add(Line(o));
        }

        if (LastSampleDay < 0 || w.Day - LastSampleDay >= SampleDays)
        {
            LastSampleDay = w.Day;
            var o = Base("colony", "colony", w.Tick, w.Day, false);
            o["population"] = w.Population;
            o["wealth"] = w.Wealth;
            lines.Add(Line(o));
        }

        SyncedDay = w.Day;
        Seen.RemoveAll(k => int.TryParse(k.AsSpan(0, k.IndexOf('|')), out var d) && d < w.Day - 1);
        return lines;
    }

    /// <summary>For a reload: the lines at or before <paramref name="tick"/>, and the ones after it (they go to
    /// <c>abandoned/</c>). The header and unreadable lines stay.</summary>
    public static (List<string> Keep, List<string> Cut) SplitAt(IEnumerable<string> lines, int tick)
    {
        var keep = new List<string>();
        var cut = new List<string>();
        foreach (var line in lines)
        {
            var t = -1;
            try
            {
                using var doc = JsonDocument.Parse(line);
                if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("tick", out var v) && v.TryGetInt32(out var parsed))
                {
                    t = parsed;
                }
            }
            catch (JsonException)
            {
            }

            (t > tick ? cut : keep).Add(line);
        }

        return (keep, cut);
    }

    // ---- Helpers ----

    private JsonObject Base(string type, string prefix, int tick, int day, bool dev)
    {
        var o = new JsonObject { ["type"] = type, ["id"] = $"{prefix}-{NextId++:0000}", ["tick"] = tick, ["day"] = day };
        if (dev)
        {
            o["dev"] = true;
        }

        return o;
    }

    private static string Line(JsonObject o) => o.ToJsonString(Json);

    private static JsonArray Array(IEnumerable<string> items) => new(items.Select(i => (JsonNode?)JsonValue.Create(i)).ToArray());

    private static void Optional(JsonObject o, string key, string value)
    {
        if (value.Length > 0)
        {
            o[key] = value;
        }
    }

    private static void AddIds(JsonObject o, string key, IReadOnlyList<string>? ids)
    {
        if (ids is { Count: > 0 })
        {
            o[key] = Array(ids);
        }
    }

    /// <summary>The power a news kind belongs to ("Empire" → empire), or null for other news.</summary>
    private static string? PowerOf(string kind) => kind switch
    {
        "Empire" => "empire",
        "HollowChoir" or "Choir" => "choir",
        War.WarInHeaven.NewsKind => "war",
        _ => null,
    };

    /// <summary>Game text without its rich-text markup: Dev Mode's grey source tag, e.g.
    /// <c>&lt;color=#a0a0a0&gt;(Model, plot-letter/v3)&lt;/color&gt;</c>, is dropped whole, other tags lose their markup,
    /// and Windows line ends become <c>\n</c>.</summary>
    public static string Plain(string text)
    {
        var t = SourceTag.Replace(text, "");
        t = RichTag.Replace(t, "");
        return t.Replace("\r\n", "\n").Trim();
    }

    private static readonly Regex SourceTag = new(@"\s*<color=#a0a0a0>\([^)]*\)</color>", RegexOptions.CultureInvariant);
    private static readonly Regex RichTag = new(@"</?(?:color|b|i|size)(?:=[^>]*)?>", RegexOptions.CultureInvariant);

    /// <summary>Text with a capital and a full stop, as the entries' text fields are.</summary>
    public static string Sentence(string text)
    {
        var t = text.Trim();
        if (t.Length == 0)
        {
            return t;
        }

        t = char.ToUpperInvariant(t[0]) + t[1..];
        return t[^1] is '.' or '!' or '?' ? t : t + ".";
    }

    /// <summary>Prose split into sentences (for a bulletin's narration lines).</summary>
    public static IReadOnlyList<string> Sentences(string text) =>
        System.Text.RegularExpressions.Regex.Split(text.Replace("\r", "", StringComparison.Ordinal).Trim(), @"(?<=[.!?])\s+")
            .Select(s => s.Trim()).Where(s => s.Length > 0).ToList();

    private static string Names(IReadOnlyList<string> names) =>
        names.Count <= 1 ? string.Join("", names) : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";

    /// <summary>A stable 32-bit FNV-1a hash as hex (string.GetHashCode differs between runs).</summary>
    public static string Hash(string text)
    {
        var h = 2166136261u;
        foreach (var c in text)
        {
            h = (h ^ c) * 16777619u;
        }

        return h.ToString("x8", System.Globalization.CultureInfo.InvariantCulture);
    }

    public void Expose(IArchive archive)
    {
        archive.Value(ref ColonyId, "colonyId", "");
        archive.Value(ref StartedTick, "startedTick", -1);
        archive.Value(ref NextId, "nextId", 1);
        archive.Value(ref SyncedDay, "syncedDay", -1);
        archive.Strings(ref Seen, "seen");
        archive.Strings(ref KnownPawns, "knownPawns");
        archive.Strings(ref KnownLooks, "knownLooks");
        archive.Strings(ref KnownFactions, "knownFactions");
        archive.Value(ref KnownHome, "knownHome", "");
        archive.Strings(ref KnownPlaces, "knownPlaces");
        archive.Value(ref LastSampleDay, "lastSampleDay", -1);
        ColonyId ??= "";
        KnownHome ??= "";
        KnownPlaces ??= [];
        if (NextId < 1)
        {
            NextId = 1;
        }
    }
}

/// <summary>The game's defs mapped to the drawn styles of the video templates (Pawn.jsx): plain keyword rules.</summary>
public static class Looks
{
    public static string HairStyle(string defName)
    {
        var d = defName.ToLowerInvariant();
        return d switch
        {
            "" or "bald" or "shaved" or "nohair" => "bald",
            _ when d.Contains("bun", StringComparison.Ordinal) || d.Contains("pony", StringComparison.Ordinal) || d.Contains("braid", StringComparison.Ordinal) => "bun",
            _ when d.Contains("long", StringComparison.Ordinal) || d.Contains("flowy", StringComparison.Ordinal) || d.Contains("wavy", StringComparison.Ordinal) || d.Contains("mop", StringComparison.Ordinal) => "long",
            _ when d.Contains("buzz", StringComparison.Ordinal) || d.Contains("crew", StringComparison.Ordinal) || d.Contains("mohawk", StringComparison.Ordinal) || d.Contains("shav", StringComparison.Ordinal) => "crop",
            _ => "short",
        };
    }

    /// <summary>The outer garment: <paramref name="defName"/> of the shell (or the middle layer, or the shirt).</summary>
    public static string Apparel(string defName)
    {
        var d = defName.ToLowerInvariant();
        return d switch
        {
            _ when d.Contains("royal", StringComparison.Ordinal) || d.Contains("prestige", StringComparison.Ordinal) || d.Contains("imperial", StringComparison.Ordinal) => "imperial",
            _ when d.Contains("armor", StringComparison.Ordinal) || d.Contains("flak", StringComparison.Ordinal) || d.Contains("plate", StringComparison.Ordinal) || d.Contains("mechlord", StringComparison.Ordinal) => "armor",
            _ when d.Contains("robe", StringComparison.Ordinal) || d.Contains("cape", StringComparison.Ordinal) || d.Contains("tribal", StringComparison.Ordinal) => "robe",
            _ when d.Contains("duster", StringComparison.Ordinal) || d.Contains("parka", StringComparison.Ordinal) || d.Contains("jacket", StringComparison.Ordinal) || d.Contains("coat", StringComparison.Ordinal) => "duster",
            _ when d.Contains("apron", StringComparison.Ordinal) || d.Contains("smock", StringComparison.Ordinal) => "apron",
            _ when d.Contains("suit", StringComparison.Ordinal) || d.Contains("formal", StringComparison.Ordinal) => "suit",
            _ => "tunic",
        };
    }

    public static string Gear(string defName, bool ranged, bool melee)
    {
        var d = defName.ToLowerInvariant();
        return d switch
        {
            "" => "none",
            _ when d.Contains("bow", StringComparison.Ordinal) => "bow",
            _ when ranged => "rifle",
            _ when d.Contains("staff", StringComparison.Ordinal) || d.Contains("spear", StringComparison.Ordinal) || d.Contains("zeus", StringComparison.Ordinal) => "staff",
            _ when melee => "hammer",
            _ => "none",
        };
    }

    public static string Body(string bodyTypeDefName) => bodyTypeDefName switch
    {
        "Thin" => "thin",
        "Hulk" => "hulk",
        "Fat" => "fat",
        "Child" or "Baby" => "child",
        _ => "average",
    };
}
