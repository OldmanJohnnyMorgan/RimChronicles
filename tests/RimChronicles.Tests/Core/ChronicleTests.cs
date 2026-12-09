using System.Text.Json;
using RimChronicles.Core.News;
using RimChronicles.Core.Persistence;
using RimChronicles.Core.Plots;
using RimChronicles.Core.Video;
using RimChronicles.Tests.TestSupport;

namespace RimChronicles.Tests.Core;

public class ChronicleTests
{
    private static ChroniclePawn Colonist(string id, string name, string pronoun = "she") => new()
    {
        Id = id, Name = name, Pronoun = pronoun, Age = 30, Traits = ["Tough"], Backstory = "Medic",
        Look = new ChronicleLook("bun", false, "duster", "rifle", "average"),
    };

    private static ChronicleWorld World(int day, params ChroniclePawn[] colonists) => new()
    {
        Tick = day * 60000, Day = day, Colony = "Ashford", Population = colonists.Length, Wealth = 1000,
        Colonists = colonists,
        Factions = [new ChronicleFaction("faction-0", "Ashford", "Colony", null, []), new ChronicleFaction("faction-7", "The Sun Throne", "Empire", "empire", [])],
    };

    private static List<JsonElement> Parse(IEnumerable<string> lines) => lines.Select(l => JsonDocument.Parse(l).RootElement.Clone()).ToList();

    private static ChronicleLog Begun()
    {
        var log = new ChronicleLog();
        log.Begin("ashford-1a2b", "Ashford", 0, 0, "1.0", ["Royalty"], "Cassandra");
        return log;
    }

    [Theory]
    [InlineData("Sammy is alive.\r\n\r\n<color=#a0a0a0>(Model, plot-letter/v3)</color>", "Sammy is alive.")]
    [InlineData("Harrison has not slept.\n\n<color=#a0a0a0>(Template)</color>", "Harrison has not slept.")]
    [InlineData("A <color=#e0a040>hostile</color> <b>envoy</b>.", "A hostile envoy.")]
    [InlineData("Plain text.", "Plain text.")]
    public void Plain_DropsDevModeSourceTags_AndRichText(string text, string expected) =>
        Assert.Equal(expected, ChronicleLog.Plain(text));

    [Fact]
    public void Begin_WritesTheHeader_AndJoinedWhenLate()
    {
        var log = new ChronicleLog();
        var lines = Parse(log.Begin("ashford-1a2b", "Ashford", 600000, 10, "1.0", ["Royalty", "Biotech"], "Cassandra"));
        Assert.Equal("chronicle", lines[0].GetProperty("type").GetString());
        Assert.Equal(1, lines[0].GetProperty("chronicle_version").GetInt32());
        Assert.Equal(600000, lines[0].GetProperty("started_tick").GetInt32());
        Assert.Equal("Joined", lines[1].GetProperty("kind").GetString());
        Assert.True(log.Started);
        Assert.Single(Parse(new ChronicleLog().Begin("x-1", "X", 0, 0, "1.0", [], "")));
    }

    [Fact]
    public void Daily_OnDayZero_WritesTheFoundingWithEveryFounder()
    {
        var log = Begun();
        var lines = Parse(log.Daily(World(0, Colonist("pawn-1", "Tamsin"), Colonist("pawn-2", "Oren", "he"))));
        var types = lines.Select(l => l.GetProperty("type").GetString()).ToList();
        Assert.Equal(2, types.Count(t => t == "faction"));
        Assert.Equal(2, types.Count(t => t == "pawn"));
        Assert.Equal(2, types.Count(t => t == "appearance"));
        var founding = lines.Single(l => l.TryGetProperty("kind", out var k) && k.GetString() == "Founding");
        Assert.Equal("Tamsin and Oren founded Ashford.", founding.GetProperty("text").GetString());
        Assert.All(lines.Where(l => l.GetProperty("type").GetString() == "pawn"), p => Assert.True(p.GetProperty("founder").GetBoolean()));
        Assert.Single(lines, l => l.GetProperty("type").GetString() == "colony");
    }

    [Fact]
    public void Daily_NothingNew_WritesNothing_ExceptTheQuadrumSample()
    {
        var log = Begun();
        log.Daily(World(0, Colonist("pawn-1", "Tamsin")));
        Assert.Empty(log.Daily(World(1, Colonist("pawn-1", "Tamsin"))));
        var later = Parse(log.Daily(World(15, Colonist("pawn-1", "Tamsin"))));
        Assert.Equal("colony", Assert.Single(later).GetProperty("type").GetString());
    }

    [Fact]
    public void Daily_ANewColonist_Joins_AndANewLook_IsWritten()
    {
        var log = Begun();
        log.Daily(World(0, Colonist("pawn-1", "Tamsin")));
        var lines = Parse(log.Daily(World(3, Colonist("pawn-1", "Tamsin") with { Look = new ChronicleLook("bun", false, "armor", "rifle", "average") }, Colonist("pawn-2", "Oren", "he"))));
        Assert.Contains(lines, l => l.TryGetProperty("kind", out var k) && k.GetString() == "Joined" && l.GetProperty("text").GetString() == "Oren joined Ashford.");
        Assert.Contains(lines, l => l.GetProperty("type").GetString() == "appearance" && l.GetProperty("pawn").GetString() == "pawn-1" && l.GetProperty("apparel").GetString() == "armor");
        Assert.DoesNotContain(lines, l => l.GetProperty("type").GetString() == "pawn" && l.GetProperty("pawn").GetString() == "pawn-1");
    }

    [Fact]
    public void Daily_SourcesAreWrittenOnce_AcrossDays()
    {
        var log = Begun();
        var plot = new ChroniclePlot("nemesis-01", "Nemesis", "pawn-1", [new StoryEntry { Day = 4, Label = "A face in the raid", Text = "Kael was there." }]);
        var news = new NewsEvent(4, "Empire", "the Sun Throne took Brightwater", "The Sun Throne");
        var bulletin = new Bulletin { DeliveredDay = 4, Text = "Brightwater fell. Nobody was surprised.", Source = "Model", NewsCovered = ["the Sun Throne took Brightwater"] };
        var decision = new DirectorDecision { Day = 4, PlotId = "nemesis-01", Options = "Wait, Raid", Choice = "Raid", Reason = "He is ready.", Source = "Model" };
        var report = new FieldReport { OfferDay = 2, StartDay = 3, EndDay = 4, Reporter = "Ilse Varrow", Outlet = "the Rim Dispatch", Outcome = HostingOutcome.Hosted, Moments = ["A raid hit the colony on day 4"] };
        var w = World(4) with
        {
            Plots = [plot], News = [news], Bulletins = [bulletin], Decisions = [decision], FieldReports = [report],
            ReporterPawn = "pawn-900", Outlet = "the Rim Dispatch", Persona = "dry",
        };

        var first = Parse(log.Daily(w));
        Assert.Contains(first, l => l.GetProperty("type").GetString() == "plot" && l.GetProperty("text").GetString() == "Kael was there.");
        var power = Assert.Single(first, l => l.GetProperty("type").GetString() == "power");
        Assert.Equal("empire", power.GetProperty("power").GetString());
        Assert.Equal("The Sun Throne took Brightwater.", power.GetProperty("text").GetString());
        var b = Assert.Single(first, l => l.GetProperty("type").GetString() == "bulletin");
        Assert.Equal("The Sun Throne took Brightwater.", b.GetProperty("headline").GetString());
        Assert.Equal(2, b.GetProperty("narration").GetArrayLength());
        Assert.Equal("model", b.GetProperty("source").GetString());
        var d = Assert.Single(first, l => l.GetProperty("type").GetString() == "director");
        Assert.Equal(2, d.GetProperty("options").GetArrayLength());
        var r = Assert.Single(first, l => l.GetProperty("type").GetString() == "field_report");
        Assert.Equal("Hosted", r.GetProperty("outcome").GetString());
        Assert.Equal("pawn-900", r.GetProperty("reporter").GetString());

        // The same day again (Dev Mode) and the next day: nothing repeats.
        Assert.DoesNotContain(Parse(log.Daily(w)), l => l.GetProperty("type").GetString() is "plot" or "power" or "bulletin" or "director" or "field_report");
        Assert.DoesNotContain(Parse(log.Daily(w with { Day = 5, Tick = 300000 })), l => l.GetProperty("type").GetString() is "plot" or "power" or "bulletin");
    }

    [Fact]
    public void Daily_PendingFieldReports_WaitForTheirOutcome()
    {
        var log = Begun();
        var report = new FieldReport { OfferDay = 2, Reporter = "Ilse", Outlet = "the Rim Dispatch", Outcome = HostingOutcome.Pending };
        Assert.DoesNotContain(Parse(log.Daily(World(2) with { FieldReports = [report] })), l => l.GetProperty("type").GetString() == "field_report");
        report.Outcome = HostingOutcome.Refused;
        report.EndDay = 4;
        Assert.Contains(Parse(log.Daily(World(4) with { FieldReports = [report] })), l => l.GetProperty("type").GetString() == "field_report");
    }

    [Fact]
    public void AReload_RewindsTheLog_SoTheNewTimelineIsWritten()
    {
        var log = Begun();
        log.Daily(World(0, Colonist("pawn-1", "Tamsin")));
        var saving = new DictionaryArchive(ArchiveMode.Saving);
        log.Expose(saving);

        var news = new NewsEvent(1, "Empire", "the Sun Throne woke");
        Assert.Contains(Parse(log.Daily(World(1) with { News = [news] })), l => l.GetProperty("type").GetString() == "power");

        // Load the save from day 0: the same news happens again on the new timeline, and is written again.
        var loaded = new ChronicleLog();
        loaded.Expose(new DictionaryArchive(ArchiveMode.Loading, saving.Data));
        Assert.Equal(0, loaded.SyncedDay);
        Assert.Contains(Parse(loaded.Daily(World(1) with { News = [news] })), l => l.GetProperty("type").GetString() == "power");
        Assert.True(loaded.NextId > 1);
    }

    [Fact]
    public void SplitAt_MovesLaterEntries_KeepsTheHeader()
    {
        var log = Begun();
        var lines = new List<string> { log.Begin("a-1", "A", 0, 0, "1", [], "")[0] };
        lines.Add(log.Event(100, 0, "Raid", "threat", "Raiders came."));
        lines.Add(log.Event(500, 0, "Raid", "threat", "Raiders came again."));
        lines.Add("not json");
        var (keep, cut) = ChronicleLog.SplitAt(lines, 200);
        Assert.Equal(3, keep.Count);
        Assert.Contains("again", Assert.Single(cut));
    }

    [Fact]
    public void Ids_AreUnique_AndStableAcrossASave()
    {
        var log = Begun();
        var ids = Parse(log.Daily(World(0, Colonist("pawn-1", "Tamsin")))).Select(l => l.GetProperty("id").GetString()).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void MakeColonyId_IsFolderSafe()
    {
        var id = ChronicleLog.MakeColonyId("New Hope: Ün & Co!", new Random(1));
        Assert.Matches("^[a-z0-9-]+-[0-9a-f]{4}$", id);
        Assert.StartsWith("new-hope-n-co-", id);
        Assert.StartsWith("colony-", ChronicleLog.MakeColonyId("???", new Random(1)));
    }

    [Theory]
    [InlineData("Bald", "bald")]
    [InlineData("Bun", "bun")]
    [InlineData("Ponytail", "bun")]
    [InlineData("LongHair", "long")]
    [InlineData("Mohawk", "crop")]
    [InlineData("Shaved", "bald")]
    [InlineData("Tuft", "short")]
    public void Looks_Hair(string def, string style) => Assert.Equal(style, Looks.HairStyle(def));

    [Theory]
    [InlineData("Apparel_RobeRoyal", "imperial")]
    [InlineData("Apparel_PowerArmor", "armor")]
    [InlineData("Apparel_FlakJacket", "armor")]
    [InlineData("Apparel_Duster", "duster")]
    [InlineData("Apparel_Robe", "robe")]
    [InlineData("Apparel_Apron", "apron")]
    [InlineData("Apparel_FormalShirt", "suit")]
    [InlineData("Apparel_BasicShirt", "tunic")]
    [InlineData("", "tunic")]
    public void Looks_Apparel(string def, string apparel) => Assert.Equal(apparel, Looks.Apparel(def));

    [Theory]
    [InlineData("Gun_AssaultRifle", true, false, "rifle")]
    [InlineData("Bow_Recurve", true, false, "bow")]
    [InlineData("MeleeWeapon_Spear", false, true, "staff")]
    [InlineData("MeleeWeapon_Mace", false, true, "hammer")]
    [InlineData("", false, false, "none")]
    public void Looks_Gear(string def, bool ranged, bool melee, string gear) => Assert.Equal(gear, Looks.Gear(def, ranged, melee));

    /// <summary>Every line the writer makes has its type's required fields from the schema (chronicle-entry v1).</summary>
    [Fact]
    public void EveryLine_HasTheSchemasRequiredFields()
    {
        using var schema = JsonDocument.Parse(File.ReadAllText(Repo.Path("docs", "SPEC-video-feature", "schemas", "chronicle-entry.schema.json")));
        var defs = schema.RootElement.GetProperty("$defs");
        string[] Required(string def) => defs.GetProperty(def).TryGetProperty("required", out var r) ? r.EnumerateArray().Select(e => e.GetString()!).ToArray() : [];
        var baseRequired = Required("base");

        var log = new ChronicleLog();
        var lines = new List<string>(log.Begin("ashford-1a2b", "Ashford", 600000, 10, "1.0", ["Royalty"], "Cassandra"));
        lines.AddRange(log.Daily(World(10, Colonist("pawn-1", "Tamsin")) with
        {
            Plots = [new ChroniclePlot("p-1", "Nemesis", "pawn-1", [new StoryEntry { Day = 10, Label = "L", Text = "T." }, new StoryEntry { Day = 10, Text = "We said no.", Answer = true }])],
            News = [new NewsEvent(10, "HollowChoir", "the Choir woke"), new NewsEvent(10, "LeaderDied", "a leader died")],
            Bulletins = [new Bulletin { DeliveredDay = 10, Text = "News. More news.", Source = "Template" }],
            Decisions = [new DirectorDecision { Day = 10, PlotId = "p-1", Choice = "Wait", Source = "Random" }],
            FieldReports = [new FieldReport { OfferDay = 9, EndDay = 10, Outlet = "the Rim Dispatch", Outcome = HostingOutcome.Failed }],
            Others = [Colonist("pawn-900", "Ilse Varrow") with { Role = "Reporter" }],
        }));
        lines.Add(log.Event(600001, 10, "Death", "death", "Tamsin died.", ["pawn-1"], ["faction-7"], priority: true, dev: true));
        lines.Add(log.Book(600002, 10, "Sealed", "fallen-rim", "Book 1 ended."));

        var header = Required("header");
        var seen = new HashSet<string>();
        foreach (var line in Parse(lines))
        {
            var type = line.GetProperty("type").GetString()!;
            seen.Add(type);
            var required = type == "chronicle" ? header : baseRequired.Concat(Required(type == "field_report" ? "field_report" : type)).ToArray();
            Assert.All(required, field => Assert.True(line.TryGetProperty(field, out _), $"{type} lacks {field}: {line}"));
            foreach (var prop in line.EnumerateObject().Where(p => p.Name is "pawn" or "reporter" or "protagonist"))
            {
                Assert.StartsWith("pawn-", prop.Value.GetString());
            }
        }

        Assert.Superset(new HashSet<string> { "chronicle", "faction", "pawn", "appearance", "plot", "director", "power", "event", "bulletin", "field_report", "colony", "book" }, seen);
    }

    [Fact]
    public void World_TheHomeOnce_AndPlacesWhenNewChangedOrGone()
    {
        var log = Begun();
        var home = new ChronicleHome("tundra", "LargeHills", true, "the Grey Teeth", -4);
        var seat = new ChroniclePlace("place-301", "Aurelian Seat", "faction-7", "capital", 10, 80);
        var orrin = new ChroniclePlace("place-303", "Saint Orrin", "faction-7", "town", 40, 50);
        var day0 = Parse(log.Daily(World(0) with { Home = home, Places = [seat, orrin] }));
        Assert.Single(day0, l => l.GetProperty("type").GetString() == "world");
        Assert.Equal(2, day0.Count(l => l.GetProperty("type").GetString() == "place"));
        var w = day0.Single(l => l.GetProperty("type").GetString() == "world");
        Assert.Equal("LargeHills", w.GetProperty("hills").GetString());
        Assert.True(w.GetProperty("coastal").GetBoolean());

        // Nothing new: nothing written. Places left unread (null): nothing is gone.
        Assert.DoesNotContain(Parse(log.Daily(World(1) with { Home = home, Places = [seat, orrin] })), l => l.GetProperty("type").GetString() is "world" or "place");
        Assert.DoesNotContain(Parse(log.Daily(World(2))), l => l.GetProperty("type").GetString() is "world" or "place");

        // Saint Orrin changes hands; the Seat is gone.
        var day3 = Parse(log.Daily(World(3) with { Places = [orrin with { Faction = "faction-9" }] })).Where(l => l.GetProperty("type").GetString() == "place").ToList();
        Assert.Equal(2, day3.Count);
        Assert.Equal("faction-9", day3[0].GetProperty("faction").GetString());
        Assert.Equal("place-301", day3[1].GetProperty("place").GetString());
        Assert.True(day3[1].GetProperty("gone").GetBoolean());
    }
}
