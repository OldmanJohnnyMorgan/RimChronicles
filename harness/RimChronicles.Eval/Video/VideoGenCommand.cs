using System.Text.Json.Nodes;
using RimChronicles.Core.Choir;
using RimChronicles.Core.Empire;
using RimChronicles.Core.News;
using RimChronicles.Core.Plots;
using RimChronicles.Core.Plots.Nemesis;
using RimChronicles.Core.Powers;
using RimChronicles.Core.Snapshots;
using RimChronicles.Core.Video;
using RimChronicles.Core.War;

namespace RimChronicles.Eval.Video;

/// <summary>
/// The video test set (video plan V12): one synthetic package per ending card, built the way the game builds one. A
/// seeded chronicle (founding, raids, a nemesis, the powers, bulletins, a field report, deaths), the ending as the game
/// records it (<see cref="GameEnd.ForFall"/> for falls, the template epilogue or eulogy), then
/// <see cref="VideoPackage.Files"/>, as Export for video writes it. Render them with <c>video-pack</c>.
/// </summary>
public static class VideoGenCommand
{
    private const int Ticks = 60000;
    private const string Outlet = "the Rim Dispatch";

    private static readonly string[] Colonies = ["Ashford", "Marrow Hold", "Saltreach", "Coldwater", "Brightmoor", "Kettle Rock"];
    private static readonly (string Name, string Full, string Pronoun, ChronicleLook Look, string Deed)[] People =
    [
        ("Tamsin", "Tamsin Hale", "she", new("bun", false, "duster", "rifle", "average"), "held the gate through the long winter"),
        ("Oren", "Oren Vask", "he", new("short", true, "armor", "hammer", "hulk"), "built the walls by hand"),
        ("Mireille", "Mireille Dunn", "she", new("long", false, "apron", "none", "thin"), "kept the sick alive"),
        ("Joss", "Joss Kepler", "he", new("crop", false, "tunic", "bow", "average"), "fed the colony from the hunt"),
        ("Ada", "Ada Strand", "she", new("short", false, "suit", "rifle", "average"), "spoke for the colony to the powers"),
        ("Bram", "Bram Oakes", "he", new("bald", true, "robe", "staff", "fat"), "planted the first fields"),
    ];

    private static readonly (string Id, string Name, string Kind, string? Power)[] Factions =
    [
        ("faction-0", "", "Colony", null),
        ("faction-7", "The Sun Throne", "Empire", "empire"),
        ("faction-9", "the Hollow Choir", "Choir", "choir"),
        ("faction-12", "the Red Knives", "Pirate", null),
        ("faction-14", "the Ashen Tribe", "Tribal", null),
    ];

    public static int Run(int seed, IReadOnlyList<string>? cards, string outDir, string repoRoot, TextWriter log)
    {
        var videoRoot = Path.Combine(repoRoot, "Video");
        var schema = Path.Combine(repoRoot, "docs", "SPEC-video-feature", "schemas", "manifest.schema.json");
        var fonts = Path.Combine(videoRoot, "Cards", "fonts");
        var kit = new PackageKit
        {
            ReadVideo = rel => File.Exists(Path.Combine(videoRoot, rel)) ? File.ReadAllText(Path.Combine(videoRoot, rel)) : null,
            Schema = File.Exists(schema) ? File.ReadAllText(schema) : null,
            Fonts = Directory.GetFiles(fonts, "*.woff2").ToDictionary(f => Path.GetFileName(f), f => Convert.ToBase64String(File.ReadAllBytes(f))),
        };

        var wanted = VideoEndings.All.Where(e => cards is null || cards.Count == 0 || cards.Contains(e.Id)).ToList();
        if (cards is { Count: > 0 } && cards.FirstOrDefault(c => !VideoEndings.TryGet(c, out _)) is { } unknown)
        {
            throw new ArgumentException($"video-gen --cards: no ending card '{unknown}'.");
        }

        foreach (var (ending, index) in wanted.Select((e, i) => (e, i)))
        {
            var export = Export(ending, new Random(seed * 1000 + VideoEndings.All.ToList().IndexOf(ending)));
            var folder = Path.Combine(outDir, ending.Id);
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            Directory.CreateDirectory(Path.Combine(folder, "cards"));
            var files = VideoPackage.Files(export, kit);
            foreach (var (path, text) in files)
            {
                File.WriteAllText(Path.Combine(folder, path), text);
            }

            var shots = ((JsonArray?)JsonNode.Parse(files.First(f => f.Path == "manifest.json").Text)?["shots"])?.Count ?? 0;
            log.WriteLine($"{ending.Id,-20} {(string?)export["header"]!["colony"],-12} {((JsonArray)export["entries"]!).Count,3} entries, {shots,2} shots -> {folder}");
        }

        log.WriteLine($"Wrote {wanted.Count} packages to {outDir}");
        return 0;
    }

    /// <summary>One colony's export, ending on <paramref name="ending"/>.</summary>
    public static JsonObject Export(VideoEnding ending, Random rng)
    {
        var colony = Colonies[rng.Next(Colonies.Length)];
        var log = new ChronicleLog();
        var colonyId = ChronicleLog.MakeColonyId(colony, rng);
        var lines = new List<string>(log.Begin(colonyId, colony, 0, 0, "1.0", ["Royalty", "Ideology", "Biotech", "Anomaly", "Odyssey"], "Cassandra Classic"));
        var cast = People.OrderBy(_ => rng.Next()).Take(4).Select((p, i) => new ChroniclePawn
        {
            Id = $"pawn-{101 + i}", Name = p.Name, FullName = p.Full, Pronoun = p.Pronoun, Age = 22 + rng.Next(30), Look = p.Look,
            Role = i == 0 ? "Protagonist" : "Colonist", Faction = "faction-0",
        }).ToList();
        var deeds = cast.ToDictionary(p => p.Id, p => People.First(x => x.Name == p.Name).Deed);
        var nemesis = new ChroniclePawn
        {
            Id = "pawn-900", Name = "Varga", FullName = "Varga the Hook", Pronoun = "he", Role = "Nemesis", Faction = "faction-12",
            Look = new ChronicleLook("crop", true, "armor", "rifle", "hulk"),
        };
        var factions = Factions.Select(f => new ChronicleFaction(f.Id, f.Id == "faction-0" ? colony : f.Name, f.Kind, f.Power, [])).ToList();
        var lastDay = 70 + rng.Next(50);
        var dead = new List<string>();
        var pirate = "the Red Knives";
        var bulletins = new List<Bulletin>();
        var plotStory = new List<StoryEntry>();
        var decisions = new List<DirectorDecision>();
        var reports = new List<FieldReport>();
        var unreported = new List<string>();
        var group = ending.Group;
        var withChoir = ending.Id.StartsWith("choral", StringComparison.Ordinal) || ending.Id is VideoEndings.Silenced or VideoEndings.FallenChoir
            || ending.Id.EndsWith("-war", StringComparison.Ordinal) || ending.Id == VideoEndings.IndependenceTotal;
        var war = ending.Id.EndsWith("-war", StringComparison.Ordinal) || ending.Id == VideoEndings.IndependenceTotal;

        // The map (V12b): the powers' capitals at seeded bearings, at least 90° apart, and their towns around them.
        // The news names the same directions, so the text and the map agree.
        var empireHeading = rng.Next(360);
        var choirHeading = (empireHeading + 90 + rng.Next(181)) % 360;
        var home = new ChronicleHome(Biomes[rng.Next(Biomes.Length)], Hills[rng.Next(Hills.Length)], rng.Next(2) == 0, rng.Next(2) == 0 ? "the Grey Teeth" : "", -5 + rng.Next(35));
        var towns = new List<(ChroniclePlace Place, int Day, string? TakenBy, int TakenDay, int GoneDay)>();
        void Town(string id, string name, string faction, string kind, int heading, int distance, int day, string? takenBy = null, int takenDay = -1, int goneDay = -1) =>
            towns.Add((new ChroniclePlace(id, name, faction, kind, (heading + 360) % 360, distance), day, takenBy, takenDay, goneDay));
        var capitalFalls = ending.Id is VideoEndings.Resistance or VideoEndings.ChoralWar or VideoEndings.IndependenceTotal ? lastDay - 2 : -1;
        var cathedralFalls = ending.Id is VideoEndings.Silenced or VideoEndings.ImperialWar or VideoEndings.IndependenceWar or VideoEndings.IndependenceTotal ? lastDay - 4 : -1;
        Town("place-301", "Aurelian Seat", "faction-7", "capital", empireHeading, 60 + rng.Next(40), 4, goneDay: capitalFalls);
        Town("place-302", "Highwater", "faction-7", "town", empireHeading - 25, 35 + rng.Next(20), 4);
        Town("place-303", "Saint Orrin", "faction-7", "town", empireHeading + 30, 45 + rng.Next(25), 4, withChoir ? "faction-9" : null, 60);
        Town("place-304", "Lantern Bay", "faction-7", "town", empireHeading + 10, 80 + rng.Next(30), 30);
        if (withChoir)
        {
            Town("place-401", "The Cathedral", "faction-9", "capital", choirHeading, 55 + rng.Next(40), 18, goneDay: cathedralFalls);
            Town("place-402", "Hollowmere", "faction-9", "town", choirHeading + 20, 40 + rng.Next(20), 18);
        }

        List<ChroniclePlace> PlacesOn(int day) => towns
            .Where(t => day >= t.Day && (t.GoneDay < 0 || day < t.GoneDay))
            .Select(t => t.TakenBy is { } by && day >= t.TakenDay ? t.Place with { Faction = by } : t.Place)
            .ToList();

        lines.AddRange(log.Daily(new ChronicleWorld { Tick = 0, Day = 0, Colony = colony, Population = cast.Count, Wealth = 9000, Colonists = cast, Factions = factions, Home = home, Places = PlacesOn(0) }));
        for (var day = 1; day <= lastDay; day++)
        {
            var news = new List<NewsEvent>();
            void N(string kind, string text) => news.Add(new NewsEvent(day, kind, text));
            if (day == 4) N("Empire", $"The Sun Throne woke in the {Compass(empireHeading)} and sent its envoys across the rim");
            if (day == 9) N("Raid", $"{pirate} raided {colony} and were driven off");
            if (day == 12)
            {
                plotStory.Add(new StoryEntry { Day = day, Label = "A raider's grudge", Text = $"{nemesis.Name} of {pirate} swore to come back for {cast[0].Name}." });
                lines.AddRange(log.Pawn(day * Ticks, day, nemesis, "nemesis"));
            }

            if (day == 18 && withChoir) N("HollowChoir", $"The Hollow Choir began to sing in the hills to the {Compass(choirHeading)}, and the mechanoids answered");
            if (day == 22) N("Trade", $"A caravan of the Ashen Tribe traded furs and medicine at {colony}");
            if (day == 26)
            {
                decisions.Add(new DirectorDecision { Day = day, PlotId = "nemesis-1", Options = "ambush,siege,wait", Choice = "ambush", Reason = $"{nemesis.Name} wants {cast[0].Name} alone, and the hunters range far.", Source = "Model" });
                plotStory.Add(new StoryEntry { Day = day, Label = "The ambush", Text = $"{nemesis.Name} caught {cast[0].Name} on the hunting trail. {cast[1].Name} drove him off." });
            }

            if (day == 30) N("Empire", ending.Id is VideoEndings.Resistance or VideoEndings.FallenEmpire
                ? $"The Sun Throne demanded tribute from {colony}, and {colony} refused"
                : $"The Sun Throne offered {colony} its protection");
            if (day == 34) N("Quest", $"{cast[2].Name} brought back a wounded traveller from the ruins");
            if (day == 40 && war) N(WarInHeaven.NewsKind, "The Sun Throne and the Hollow Choir went to war across the rim");
            if (day == 44)
            {
                lines.Add(log.Event(day * Ticks + 500, day, "Death", "death", $"{cast[3].Name} was killed by {pirate}.", [cast[3].Id], ["faction-12"], priority: true));
                dead.Add(cast[3].Id);
            }

            if (day == 50) N("Raid", $"{pirate} came back in force, and {colony} held");
            if (day == 56)
            {
                plotStory.Add(new StoryEntry { Day = day, Label = "", Text = $"{cast[0].Name} chose to hunt {nemesis.Name} down rather than wait.", Answer = true });
            }

            if (day == 60 && withChoir) N("HollowChoir", ending.Id is VideoEndings.Silenced ? $"{colony} broke the Choir's relay in the hills" : "The Hollow Choir took Saint Orrin from the Sun Throne");
            if (day == lastDay - 6 && group == EndingGroup.Victory) N(ending.Id.StartsWith("choral", StringComparison.Ordinal) ? "HollowChoir" : "Empire", "The last campaign began");
            if (day == lastDay - 3 && group == EndingGroup.Fall) N("Raid", "Smoke on the horizon: an army was coming");

            if (day is 15 or 20) // the reporter's visit: offered on 15, hosted 15–20
            {
                reports.Clear();
                reports.Add(new FieldReport
                {
                    OfferDay = 15, StartDay = 15, EndDay = day == 20 ? 20 : -1, Outlet = Outlet, Colony = colony, Reporter = "Ilse Varrow",
                    Outcome = day == 20 ? HostingOutcome.Hosted : HostingOutcome.Pending,
                    Moments = day == 20 ? [$"{cast[1].Name} showed the correspondent the walls", $"{cast[0].Name} told the story of {nemesis.Name}"] : [],
                });
            }

            unreported.AddRange(news.Select(n => ChronicleLog.Sentence(n.Text)));
            if (day % 10 == 0 && unreported.Count > 0 || day == lastDay)
            {
                var text = day == lastDay && group == EndingGroup.Fall
                    ? $"This is the Rim Dispatch with the last word from {colony}. The colony is quiet now. We will not forget its people."
                    : $"{unreported.FirstOrDefault() ?? $"The fields are in at {colony}."} {cast[0].Name} keeps watch on the gate, and the walls hold.";
                bulletins.Add(new Bulletin { DueDay = day, DeliveredDay = day, Text = text, Source = "Model", NewsCovered = unreported.ToList() });
                unreported.Clear();
            }

            lines.AddRange(log.Daily(new ChronicleWorld
            {
                Tick = day * Ticks, Day = day, Colony = colony, Population = cast.Count - dead.Count, Wealth = 9000 + day * 400,
                Colonists = cast.Where(p => !dead.Contains(p.Id)).ToList(), Factions = factions, Home = home, Places = PlacesOn(day), News = news, Bulletins = bulletins,
                FieldReports = reports, Decisions = decisions,
                Plots = [new ChroniclePlot("nemesis-1", NemesisPlot.TemplateId, cast[0].Id, plotStory)],
                ReporterPawn = "pawn-950", ReporterName = "Ilse Varrow", Outlet = Outlet, Persona = "field correspondent",
            }));
        }

        var endTick = lastDay * Ticks + 30000;
        var living = cast.Where(p => !dead.Contains(p.Id)).ToList();
        GameEnd? end = null;
        if (group == EndingGroup.Fall)
        {
            end = Fall(ending.Id, living, rng);
            foreach (var (f, i) in end.Fates.Select((f, i) => (f, i)))
            {
                var p = living.First(x => x.Id == f.Pawn);
                var by = f.ByNemesis ? nemesis.Name : FactionName(f.Faction, colony);
                var (kind, phrase) = f.Fate switch
                {
                    Fate.Killed => ("Death", $"was killed by {by}"),
                    Fate.Died => ("Death", $"died of {f.Cause.ToString().ToLowerInvariant()}"),
                    Fate.Converted => ("Converted", $"went over to {by}"),
                    Fate.Captured or Fate.Kidnapped => ("Captured", $"was carried off by {by}"),
                    _ => ("Left", "walked off into the wilds"),
                };
                lines.Add(log.Event(endTick - 3000 + i * 500, lastDay, kind, kind == "Death" ? "death" : "negative", $"{p.Name} {phrase}.", [p.Id],
                    f.Faction.Length > 0 ? [f.Faction] : null, priority: true));
                if (kind == "Death")
                {
                    dead.Add(p.Id);
                }
            }

            var eulogy = new EulogyCase
            {
                Card = end.Card, Enemy = end.Faction.Length > 0 ? FactionName(end.Faction, colony) : null, Nemesis = end.Nemesis.Length > 0 ? nemesis.Name : null,
                Converted = end.Converted, Cause = end.Cause.Length > 0 ? end.Cause : "unknown",
                People = cast.Take(4).Select(p => new EpiloguePerson { Name = p.Name, Pronoun = p.Pronoun, Deed = deeds[p.Id], Dead = true }).ToList(),
            };
            end.Meaning = EulogyTask.Meaning(eulogy, colony);
            end.KeepEpilogue(EulogyTask.Template(eulogy, colony), "template", "");
        }
        else if (group == EndingGroup.Victory)
        {
            var (mod, power, rival) = ending.Id switch
            {
                VideoEndings.Imperial => (EmpireEnding.Imperial, "The Sun Throne", null),
                VideoEndings.ImperialWar => (EmpireEnding.Imperial, "The Sun Throne", "the Hollow Choir"),
                VideoEndings.Choral => (ChoirEnding.Choral, "the Hollow Choir", null),
                VideoEndings.ChoralWar => (ChoirEnding.Choral, "the Hollow Choir", "The Sun Throne"),
                VideoEndings.Independence => (EmpireEnding.Independence, "The Sun Throne", null),
                VideoEndings.IndependenceWar => (EmpireEnding.Independence, "The Sun Throne", "the Hollow Choir"),
                VideoEndings.IndependenceTotal => (WarEnding.IndependenceTotal, "The Sun Throne", "the Hollow Choir"),
                VideoEndings.Resistance => (EmpireEnding.Resistance, "The Sun Throne", (string?)null),
                _ => (ChoirEnding.Silenced, "the Hollow Choir", (string?)null),
            };
            var c = new EpilogueCase
            {
                Ending = mod, Empire = power, Rival = rival, Stance = ending.Id == VideoEndings.Resistance ? "oppose" : "ally",
                People = cast.Select(p => new EpiloguePerson { Name = p.Name, Pronoun = p.Pronoun, Deed = deeds[p.Id], Dead = dead.Contains(p.Id) }).ToList(),
            };
            end = new GameEnd { Card = ending.Id, ModEnding = mod, Meaning = EpilogueTask.Meaning(c, colony) };
            if (ending.Id.EndsWith("-war", StringComparison.Ordinal))
            {
                end.Rival = ending.Id == VideoEndings.ChoralWar ? Power.Empire.Id : Power.Choir.Id;
                if (ending.Id == VideoEndings.IndependenceWar)
                {
                    end.Survivor = Power.Empire.Id;
                }
            }

            end.KeepEpilogue(EpilogueTask.Template(c, colony), "template", "");
        }
        else if (group == EndingGroup.Vanilla)
        {
            end = new GameEnd { Card = ending.Id, PowersStanding = withChoir ? [Power.Empire.Id, Power.Choir.Id] : [Power.Empire.Id] };
            if (ending.Slots.Contains("pawn"))
            {
                end.Pawn = cast[0].Id;
            }

            if (ending.Id == VideoEndings.Cerebrex)
            {
                end.Cerebrex = "destroyed";
            }

            end.Meaning = EndingText.Meaning(ending.Id, colony, end.Pawn.Length > 0 ? cast[0].Name : null, ["The Sun Throne"]);
        }

        if (end is not null)
        {
            end.Tick = endTick;
            end.Day = lastDay;
            end.Roster = cast.Where(p => !dead.Contains(p.Id)).Select(p => p.Id).ToList();
            end.Memorial = dead.ToList();
            lines.Add(log.Book(endTick, lastDay, "Sealed", end.Card, $"Book 1 of {colony} ended: {end.CardTitle}."));
        }

        var date = Date(lastDay);
        return ChronicleExport.Build(lines, new ExportContext
        {
            Colony = colony, ColonyId = colonyId, Card = ending.Id, CardTitle = ending.Title,
            Founded = (0, Date(0)), Ended = end is null ? null : (lastDay, date), Exported = (lastDay, date),
            ReporterPawn = "pawn-950", ReporterName = "Ilse Varrow", Outlet = Outlet,
            RosterFinal = cast.Count - dead.Count, ModVersion = "1.0", Dlc = ["Royalty", "Ideology", "Biotech", "Anomaly", "Odyssey"],
            Sealed = end is null ? null : SealedFile.Build(end, date, end.Meaning, end.Roster, end.Memorial),
            AfterwordFromTick = end?.Tick ?? -1,
        });
    }

    /// <summary>The last colonists' fates for a fall card, classified by the game's own rule.</summary>
    private static GameEnd Fall(string card, IReadOnlyList<ChroniclePawn> living, Random rng)
    {
        FateRecord F(ChroniclePawn p, Fate fate, Culprit by = Culprit.None, string faction = "", bool nemesis = false, RimCause cause = RimCause.Unknown) =>
            new() { Pawn = p.Id, Fate = fate, By = by, Faction = faction, ByNemesis = nemesis, Nemesis = nemesis ? "pawn-900" : "", Cause = cause };
        var fates = card switch
        {
            VideoEndings.FallenEmpire => living.Select(p => F(p, Fate.Killed, Culprit.Empire, "faction-7")).ToList(),
            VideoEndings.FallenChoir => living.Select((p, i) => F(p, i == 0 ? Fate.Killed : Fate.Converted, Culprit.Choir, "faction-9")).ToList(),
            VideoEndings.FallenNemesis => living.Select((p, i) => F(p, Fate.Killed, Culprit.Faction, "faction-12", nemesis: i == living.Count - 1)).ToList(),
            VideoEndings.FallenRaid => living.Select(p => F(p, Fate.Killed, Culprit.Faction, "faction-14")).ToList(),
            VideoEndings.FallenCaptured => living.Select(p => F(p, Fate.Captured, Culprit.Faction, "faction-12")).ToList(),
            _ => living.Select((p, i) => F(p, Fate.Died, cause: i == living.Count - 1 ? RimCause.Cold : (RimCause)(1 + rng.Next(4)))).ToList(),
        };
        var end = GameEnd.ForFall(fates, null, null);
        if (end.Card != card)
        {
            throw new InvalidOperationException($"video-gen: the fates for {card} classify as {end.Card}.");
        }

        return end;
    }

    private static string FactionName(string id, string colony) => Factions.FirstOrDefault(f => f.Id == id) is { Id.Length: > 0 } f
        ? f.Id == "faction-0" ? colony : f.Name
        : "raiders";

    private static readonly string[] Biomes = ["temperate forest", "boreal forest", "tundra", "arid shrubland", "desert", "tropical rainforest"];
    private static readonly string[] Hills = ["Flat", "SmallHills", "LargeHills", "Mountainous"];

    /// <summary>A heading as a compass word, the way the news names it ("north", "south-east").</summary>
    public static string Compass(int heading) =>
        new[] { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" }[(int)Math.Round(((heading % 360) + 360) % 360 / 45.0) % 8];

    private static readonly string[] Quadrums = ["Aprimay", "Jugust", "Septober", "Decembary"];

    private static string Date(int day)
    {
        var d = day % 60;
        var n = d % 15 + 1;
        var suffix = n is 1 or 21 ? "st" : n is 2 or 22 ? "nd" : n is 3 or 23 ? "rd" : "th";
        return $"{n}{suffix} of {Quadrums[d / 15]}, {5500 + day / 60}";
    }
}
