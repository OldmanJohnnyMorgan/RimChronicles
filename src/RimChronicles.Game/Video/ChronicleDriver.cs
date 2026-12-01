using LudeonTK;
using RimChronicles.Core.Plots;
using RimChronicles.Core.Plots.Nemesis;
using RimChronicles.Core.Powers;
using RimChronicles.Core.Video;
using RimChronicles.Game.Plots;
using RimChronicles.Game.Powers;
using RimChronicles.Game.Empire;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace RimChronicles.Game.Video;

/// <summary>
/// The chronicle writer (video plan V4): the colony's story as an append-only JSON-lines log in the save data folder,
/// <c>RimChronicles/chronicle/&lt;colony-id&gt;/chronicle.jsonl</c>. Once a day it reads what the game knows and
/// writes what's new; losses, joins and endings are written as they happen. A load moves entries past the loaded tick
/// to <c>abandoned/</c>. The lines are built here on the main thread; <see cref="ChronicleFiles"/> writes them.
/// </summary>
public static class ChronicleDriver
{
    /// <summary>The daily step: begins the chronicle if needed, then writes everything new.</summary>
    public static void Daily(RimChroniclesGameComponent component)
    {
        if (Faction.OfPlayer is null)
        {
            return;
        }

        var log = component.Chronicle;
        var lines = new List<string>();
        if (!log.Started)
        {
            lines.AddRange(Begin(log));
        }

        lines.AddRange(log.Daily(World(component)));
        ChronicleFiles.Append(ChronicleFiles.LogOf(log.ColonyId), lines);
    }

    /// <summary>A loaded game: entries past this tick belong to a timeline that didn't happen.</summary>
    public static void Loaded(RimChroniclesGameComponent component)
    {
        if (component.Chronicle.Started)
        {
            ChronicleFiles.Trim(component.Chronicle.ColonyId, Find.TickManager.TicksGame, DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        }
    }

    /// <summary>Writes lines made now (a loss, an ending), once the chronicle has begun.</summary>
    public static void Write(RimChroniclesGameComponent component, Func<ChronicleLog, int, int, IEnumerable<string>> make)
    {
        var log = component.Chronicle;
        if (!log.Started)
        {
            return; // the first daily sync begins it; anything before is in the game's own lists
        }

        ChronicleFiles.Append(ChronicleFiles.LogOf(log.ColonyId), make(log, Find.TickManager.TicksGame, GenDate.DaysPassed).ToList());
    }

    private static IReadOnlyList<string> Begin(ChronicleLog log)
    {
        var colony = Faction.OfPlayer.Name;
        var id = ChronicleLog.MakeColonyId(colony, new Random());
        var dlc = new List<string>();
        if (ModsConfig.RoyaltyActive)
        {
            dlc.Add("Royalty");
        }

        if (ModsConfig.IdeologyActive)
        {
            dlc.Add("Ideology");
        }

        if (ModsConfig.BiotechActive)
        {
            dlc.Add("Biotech");
        }

        if (ModsConfig.AnomalyActive)
        {
            dlc.Add("Anomaly");
        }

        if (ModsConfig.OdysseyActive)
        {
            dlc.Add("Odyssey");
        }

        var storyteller = Find.Storyteller is { } s ? $"{s.def?.label} ({s.difficultyDef?.label})" : "";
        var version = typeof(ChronicleDriver).Assembly.GetName().Version?.ToString() ?? "";
        return log.Begin(id, colony, Find.TickManager.TicksGame, GenDate.DaysPassed, version, dlc, storyteller);
    }

    /// <summary>What the game knows today, as plain data.</summary>
    public static ChronicleWorld World(RimChroniclesGameComponent component)
    {
        var protagonists = component.Plots.Active.Where(p => p.Protagonist.Kind == ProtagonistKind.Pawn).Select(p => p.Protagonist.PawnId).ToHashSet();
        var colonists = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists
            .Select(p => PawnOf(p, protagonists.Contains(p.ThingID) ? "Protagonist" : "Colonist"))
            .ToList();

        var others = new List<ChroniclePawn>();
        if (component.ReporterPawn is { } reporter)
        {
            others.Add(PawnOf(reporter, "Reporter"));
        }

        foreach (var plot in component.Plots.Active.Where(p => p.Template == NemesisPlot.TemplateId))
        {
            if (component.Tracked(plot.Fact(NemesisPlot.NemesisId) ?? "") is { } nemesis)
            {
                others.Add(PawnOf(nemesis, "Nemesis"));
            }
        }

        var factions = Find.FactionManager.AllFactionsVisible.Where(f => !f.defeated || f.IsPlayer)
            .Select(f => new ChronicleFaction(EndingRecorder.FactionId(f), f.Name ?? f.def.label, KindOf(f), PowerOf(f), []))
            .ToList();

        var plots = component.Plots.Active.Concat(component.Plots.Finished)
            .Select(p => new ChroniclePlot(p.Id, p.Template,
                p.Protagonist.Kind == ProtagonistKind.Pawn && component.TrackedOrFind(p.Protagonist.PawnId) is { } pawn ? EndingRecorder.PawnId(pawn) : null,
                p.Story.ToList()))
            .ToList();

        var wealth = Find.Maps.Where(m => m.IsPlayerHome).Sum(m => m.wealthWatcher.WealthTotal);
        var desk = component.Desk;
        return new ChronicleWorld
        {
            Tick = Find.TickManager.TicksGame,
            Day = GenDate.DaysPassed,
            Colony = Faction.OfPlayer.Name,
            Population = colonists.Count,
            Wealth = (int)wealth,
            Colonists = colonists,
            Others = others,
            Factions = factions,
            Home = HomeOf(),
            Places = PlacesOf(component.Chronicle),
            Plots = plots,
            News = component.News.Events.ToList(),
            Bulletins = desk.Delivered.ToList(),
            FieldReports = desk.FieldReports.ToList(),
            Decisions = component.Plots.Decisions.ToList(),
            ReporterPawn = component.ReporterPawn is { } r ? EndingRecorder.PawnId(r) : "",
            ReporterName = desk.Reporter.Name,
            Outlet = desk.Reporter.Outlet,
            Persona = desk.Reporter.Persona,
        };
    }

    /// <summary>The colony's first home map on the planet's surface (not an orbital one), whose tile the map centres on.</summary>
    private static Map? SurfaceHome() =>
        Find.Maps?.Where(m => m.IsPlayerHome && m.Tile.Valid && m.Tile.Layer.IsRootSurface).OrderBy(m => m.uniqueID).FirstOrDefault();

    /// <summary>The home tile as plain values. No Unity types: the tile's fields and defs only.</summary>
    private static ChronicleHome? HomeOf()
    {
        if (SurfaceHome() is not { } map)
        {
            return null;
        }

        var tile = Find.WorldGrid[map.Tile];
        return new ChronicleHome(tile.PrimaryBiome?.label ?? "", tile.hilliness.ToString(), tile.IsCoastal, tile.feature?.name ?? "",
            (int)Math.Round(tile.temperature));
    }

    /// <summary>The powers' settlements, and any the chronicle placed before that has since changed hands, each by
    /// heading and distance from the home tile. <c>WorldGrid.GetHeadingFromTo</c> and <c>ApproxDistanceInTiles</c> take
    /// two tiles and return a float, so no Unity type reaches the mod (rule 3). A capital stays the capital while the
    /// colony has a map on it (<see cref="EmpireBeats.Capital"/> skips settlements with maps).</summary>
    private static List<ChroniclePlace>? PlacesOf(ChronicleLog log)
    {
        if (SurfaceHome() is not { } map)
        {
            return null;
        }

        var from = map.Tile;
        var grid = Find.WorldGrid;
        var powers = Power.All.Select(PowerFactions.Of).OfType<Faction>().ToList();
        var capitals = powers.Select(EmpireBeats.Capital).OfType<Settlement>().ToHashSet();
        var known = log.KnownPlaces.Select(k => k[..k.IndexOf('|')]).ToHashSet();
        var places = new List<ChroniclePlace>();
        foreach (var s in Find.WorldObjects.Settlements)
        {
            var id = $"place-{s.ID}";
            if (s.Faction is not { } owner || !(powers.Contains(owner) || known.Contains(id)) || !s.Tile.Valid || s.Tile.Layer != from.Layer)
            {
                continue;
            }

            var faction = EndingRecorder.FactionId(owner);
            var capital = powers.Contains(owner) && (capitals.Contains(s) || s.HasMap && log.KnownPlaces.Contains($"{id}|{faction}|capital"));
            places.Add(new ChroniclePlace(id, s.Name ?? s.LabelCap, faction, capital ? "capital" : "town",
                (int)Math.Round(grid.GetHeadingFromTo(from, s.Tile)), (int)Math.Round(grid.ApproxDistanceInTiles(from, s.Tile))));
        }

        return places;
    }

    public static ChroniclePawn PawnOf(Pawn pawn, string role) => new()
    {
        Id = EndingRecorder.PawnId(pawn),
        Name = pawn.LabelShort,
        FullName = pawn.Name?.ToStringFull ?? "",
        Pronoun = NemesisTracker.Pronoun(pawn),
        Age = pawn.ageTracker?.AgeBiologicalYears ?? 0,
        Traits = pawn.story?.traits?.allTraits.Select(t => t.LabelCap.ToString()).ToList() ?? [],
        Backstory = (pawn.story?.Adulthood ?? pawn.story?.Childhood)?.title ?? "",
        Role = role,
        Faction = pawn.Faction is { } f ? EndingRecorder.FactionId(f) : "",
        Title = pawn.royalty?.MostSeniorTitle?.def.label ?? "",
        Look = LookOf(pawn),
    };

    /// <summary>The pawn's look in the templates' styles. No colours yet: they're Unity types in 1.7 (plan §7).</summary>
    public static ChronicleLook? LookOf(Pawn pawn)
    {
        if (pawn.story is null)
        {
            return null;
        }

        var worn = pawn.apparel?.WornApparel ?? [];
        var outer = worn.FirstOrDefault(a => a.def.apparel?.layers.Contains(ApparelLayerDefOf.Shell) == true)
            ?? worn.FirstOrDefault(a => a.def.apparel?.layers.Contains(ApparelLayerDefOf.Middle) == true)
            ?? worn.FirstOrDefault(a => a.def.apparel?.layers.Contains(ApparelLayerDefOf.OnSkin) == true);
        var weapon = pawn.equipment?.Primary?.def;
        return new ChronicleLook(
            Looks.HairStyle(pawn.story.hairDef?.defName ?? ""),
            pawn.style?.beardDef is { } beard && beard != BeardDefOf.NoBeard,
            Looks.Apparel(outer?.def.defName ?? ""),
            Looks.Gear(weapon?.defName ?? "", weapon?.IsRangedWeapon == true, weapon?.IsMeleeWeapon == true),
            Looks.Body(pawn.story.bodyType?.defName ?? ""));
    }

    private static string KindOf(Faction f) =>
        f.IsPlayer ? "Colony"
        : f == PowerFactions.Of(Power.Empire) ? "Empire"
        : f == PowerFactions.Of(Power.Choir) ? "Choir"
        : f.def.label is { Length: > 0 } label ? char.ToUpperInvariant(label[0]) + label[1..] : f.def.defName;

    private static string? PowerOf(Faction f) =>
        f == PowerFactions.Of(Power.Empire) ? Power.Empire.Id : f == PowerFactions.Of(Power.Choir) ? Power.Choir.Id : null;

    [DebugAction("Rim Chronicles", "Video: write the chronicle now", allowedGameStates = AllowedGameStates.Playing)]
    public static void DevSync()
    {
        if (RimChroniclesGameComponent.Current is not { } component)
        {
            return;
        }

        Daily(component);
        ChronicleFiles.Flush(TimeSpan.FromSeconds(5));
        var path = ChronicleFiles.LogOf(component.Chronicle.ColonyId);
        var count = File.Exists(path) ? File.ReadLines(path).Count() : 0;
        Messages.Message($"Rim Chronicles: the chronicle has {count} lines: {path}", MessageTypeDefOf.NeutralEvent, historical: false);
    }
}
