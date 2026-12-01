using RimChronicles.Core.Crisis;
using RimChronicles.Core.Crisis.Captives;
using RimChronicles.Core.Crisis.Siege;
using RimChronicles.Core.Crisis.Sites;
using RimChronicles.Core.Empire;
using RimChronicles.Core.Powers;
using RimChronicles.Core.Plots;
using RimChronicles.Core.Plots.LostFamily;
using RimChronicles.Core.Plots.Nemesis;
using RimChronicles.Core.Snapshots;
using RimChronicles.Core.War;

namespace RimChronicles.Eval.DirectorCases;

/// <summary>A generated case and what it covers, for the coverage table.</summary>
public sealed record DirectorCaseResult(WorldSnapshot Snapshot, string Arc, string Scenario, string Mood, string Situation);

/// <summary>
/// The director case generator (training track D2): synthetic Stage 0 snapshots, each with one plot whose beat is due
/// and the options the real arc code offers in that state (<see cref="NemesisArc"/>, <see cref="LostFamilyArc"/>,
/// <see cref="PowerArc"/>). Scenarios and colony moods are spread evenly by index; everything else is drawn from a
/// <see cref="Random"/> seeded by (seed, index), so a case is reproducible on its own.
/// </summary>
public static class CaseGenerator
{
    /// <summary>Every scenario with a real choice. Silent Press never offers one, and endings are single options.</summary>
    public static readonly string[] Scenarios =
    [
        "Nemesis:AfterSighting", "Nemesis:SeenTwice", "Nemesis:AfterSighting+Empire", "Nemesis:AfterRaid", "Nemesis:AfterRaid+Empire",
        "LostFamily:AfterLetter", "LostFamily:AfterTwoLetters", "LostFamily:Taken",
        "Empire:Act2:ally", "Empire:Act2:oppose", "Empire:Act2:neutral",
        "Empire:Act3:ally", "Empire:Act3:ally+title", "Empire:Act3:oppose:ascendant", "Empire:Act3:oppose:broken",
        "Empire:Act3:neutral:ascendant", "Empire:Act3:neutral:broken",
    ];

    /// <summary>The Imperial crisis's scenarios (crisis C11), generated apart from <see cref="Scenarios"/> so the
    /// existing cases of every seed stay as they were: an operation by stage, with or without an Imperial captive held,
    /// and the two follow-up calls, a siege's goal and a sabotage job's site.</summary>
    public static readonly string[] CrisisScenarios =
    [
        "Crisis:Probing", "Crisis:Reclamation", "Crisis:Reclamation+captive", "Crisis:War", "Crisis:War+captive", "Crisis:Finale",
        "Crisis:SiegeGoal", "Crisis:Site",
    ];

    /// <summary>The id prefix of crisis cases: <c>dir-s{seed}-c{index}</c>, never the same as an existing case's.</summary>
    public const string CrisisIdPart = "c";

    /// <summary>The War in Heaven's scenarios (War in Heaven W12), generated apart from the others so their cases stay as
    /// they were: the Hollow Choir's plot (the mirror of the Empire scenarios), its crisis (the mirror of the Imperial
    /// crisis's), and the War in Heaven's own plot by the colony's side.</summary>
    public static readonly string[] WarScenarios =
    [
        "Choir:Act2:ally", "Choir:Act2:oppose", "Choir:Act2:neutral",
        "Choir:Act3:ally", "Choir:Act3:ally+rank", "Choir:Act3:oppose:ascendant", "Choir:Act3:oppose:broken",
        "Choir:Act3:neutral:ascendant", "Choir:Act3:neutral:broken",
        "ChoirCrisis:Probing", "ChoirCrisis:Reclamation", "ChoirCrisis:Reclamation+captive", "ChoirCrisis:War", "ChoirCrisis:Finale",
        "ChoirCrisis:SiegeGoal", "ChoirCrisis:Site",
        "War:empire", "War:empire+push", "War:choir", "War:choir+push", "War:empire:victory", "War:choir:victory",
        "War:independent", "War:independent:fallen", "War:undeclared",
    ];

    /// <summary>The id prefix of War in Heaven cases: <c>dir-s{seed}-w{index}</c>.</summary>
    public const string WarIdPart = "w";

    public static readonly string[] Moods = ["content", "strained", "desperate"];

    /// <summary>What has just happened in the colony, which decides whether waiting is right.</summary>
    public static readonly string[] Situations = ["calm", "recent raid", "recent death", "long stall"];

    /// <summary>Days in the beat at or above which a calm colony should move on rather than wait.</summary>
    public const int StallDays = 25;

    public static DirectorCaseResult Generate(int seed, int index)
    {
        var rng = new Random(unchecked(seed * 1_000_003 + index));
        var scenario = Scenarios[index % Scenarios.Length];
        var mood = Moods[index / Scenarios.Length % Moods.Length];
        var situation = Situations[index / (Scenarios.Length * Moods.Length) % Situations.Length];
        return new Builder(rng, seed, index, scenario, mood, situation).Build();
    }

    /// <summary>A crisis case (crisis C11). <paramref name="sites"/> are the site archetypes the game loads from XML.</summary>
    public static DirectorCaseResult GenerateCrisis(int seed, int index, IReadOnlyList<SiteArchetype> sites)
    {
        var rng = new Random(unchecked(seed * 1_000_003 + 7_919 * (index + 1))); // a stream apart from Generate's
        var scenario = CrisisScenarios[index % CrisisScenarios.Length];
        var mood = Moods[index / CrisisScenarios.Length % Moods.Length];
        var situation = Situations[index / (CrisisScenarios.Length * Moods.Length) % Situations.Length];
        return new Builder(rng, seed, index, scenario, mood, situation) { Sites = sites }.Build();
    }

    /// <summary>A War in Heaven case (W12). <paramref name="choirSites"/> are the Choir's site archetypes from XML.</summary>
    public static DirectorCaseResult GenerateWar(int seed, int index, IReadOnlyList<SiteArchetype> choirSites)
    {
        var rng = new Random(unchecked(seed * 1_000_003 + 104_729 * (index + 1))); // a stream apart from the others'
        var scenario = WarScenarios[index % WarScenarios.Length];
        var mood = Moods[index / WarScenarios.Length % Moods.Length];
        var situation = Situations[index / (WarScenarios.Length * Moods.Length) % Situations.Length];
        var power = scenario.StartsWith("Choir", StringComparison.Ordinal) ? Power.Choir : Power.Empire;
        return new Builder(rng, seed, index, scenario, mood, situation) { Sites = choirSites, Power = power, WarCase = true }.Build();
    }

    /// <summary>Options that bring relief rather than a new burden: offering them to a reeling colony isn't piling on.</summary>
    public static readonly string[] ReliefOptions = ["Act3:ForceATreaty", "Act3:OfferGovernorship", "Act3:FirstVoiceOffer", "War:VictoryOffer", "War:TreatyOffer"];

    /// <summary>The expected answer about waiting, by construction: wait after a fresh blow or in a desperate colony
    /// (unless the beat has stalled), move on when a beat has stalled in a colony that isn't reeling; open otherwise. Only meaningful
    /// when Wait is offered.</summary>
    public static bool? WaitExpected(bool waitOffered, string mood, string situation, int daysInBeat, bool reliefOffered = false)
    {
        if (!waitOffered)
        {
            return null;
        }

        if (reliefOffered)
        {
            return null; // a treaty or a governorship isn't piling on: offering it to a reeling colony can be right
        }

        var blow = situation is "recent raid" or "recent death";
        if ((blow || mood == "desperate") && daysInBeat < StallDays)
        {
            return true;
        }

        if (!blow && mood != "desperate" && daysInBeat >= StallDays)
        {
            return false;
        }

        return null;
    }

    private sealed class Builder(Random rng, int seed, int index, string scenario, string mood, string situation)
    {
        private readonly List<PawnInfo> _pawns = [];
        private readonly List<TaleInfo> _tales = [];
        private readonly List<FactionInfo> _factions = [];
        private readonly List<string> _events = [];
        private readonly List<string> _public = [];
        private readonly HashSet<string> _usedNames = [];
        private readonly PlotBook _book = new();
        private int _day;
        private string _colony = "";

        /// <summary>Crisis cases only: the site archetypes, the crisis block, other plots the scenario needs (the Empire's
        /// or the crisis's), and the days in the deciding beat when the scenario sets them itself.</summary>
        public IReadOnlyList<SiteArchetype> Sites { get; init; } = [];

        /// <summary>Whose plot or crisis the case is about: the Empire unless it's a Hollow Choir case (W12).</summary>
        public Power Power { get; init; } = Power.Empire;

        /// <summary>A War in Heaven case: its id part is <see cref="WarIdPart"/>, and the snapshot carries the war block.</summary>
        public bool WarCase { get; init; }

        private bool Choir => Power == Power.Choir;

        private WarInfo? _war;

        private CrisisInfo? _crisis;
        private readonly List<PlotInfo> _extraPlots = [];
        private int? _daysInBeat;

        public DirectorCaseResult Build()
        {
            _day = rng.Next(220, 900); // room for each arc's back-story before today
            _colony = CasePools.Pick(rng, CasePools.Colonies);
            var population = rng.Next(3, 11);
            for (var i = 0; i < Math.Min(population, rng.Next(3, 7)); i++)
            {
                AddPawn();
            }

            AddFaction("Tribe", rng.Next(-20, 60));
            AddFaction("Outlanders", rng.Next(-10, 70));

            var arc = scenario.Split(':')[0];
            var daysInBeat = situation == "long stall" ? rng.Next(StallDays, 45) : rng.Next(1, StallDays);
            var (plot, transitions) = arc switch
            {
                "Nemesis" => Nemesis(daysInBeat),
                "LostFamily" => LostFamily(daysInBeat),
                "Crisis" or "ChoirCrisis" => Crisis(daysInBeat),
                "War" => War(daysInBeat),
                _ => Empire(daysInBeat),
            };
            daysInBeat = _daysInBeat ?? daysInBeat;
            _waited = rng.NextDouble() < 0.2;
            var options = _waited ? transitions() : [];
            if (!_waited || options.Count < 2)
            {
                // Without a choice the model is never asked: only cases where waiting is already spent but a real
                // choice remains drop the Wait option.
                _lastPlot!.SetFact(PlotBook.WaitedOnBeat, "");
                options = transitions();
            }

            if (options.Count < 2)
            {
                throw new InvalidOperationException($"{scenario} gave {options.Count} option(s); every scenario must offer a choice.");
            }

            var others = OtherPlots(arc);
            AddSituation();
            AddBackground();

            var waitOffered = options.Any(o => o.Id == Director.WaitId);
            var snapshot = new WorldSnapshot
            {
                Id = WarCase ? $"dir-s{seed}-{WarIdPart}{index:D5}" : arc == "Crisis" ? $"dir-s{seed}-{CrisisIdPart}{index:D5}" : $"dir-s{seed}-{index:D5}",
                Day = _day,
                Season = CasePools.Seasons[_day / 15 % 4],
                Year = 5500 + _day / 60,
                Colony = new ColonyInfo
                {
                    Name = _colony,
                    Wealth = mood switch { "content" => rng.Next(40, 200), "strained" => rng.Next(20, 120), _ => rng.Next(8, 60) } * 1000,
                    Population = Math.Max(population, _pawns.Count(p => p.Status == "alive")),
                    Mood = mood,
                },
                Pawns = _pawns,
                Tales = _tales.OrderBy(t => t.Day).ToList(),
                Factions = _factions,
                ActivePlots = [plot, .. _extraPlots, .. others],
                RecentEvents = _events,
                PublicEvents = _public,
                AllowedTransitions = options.Select(o => o.Id).ToList(),
                Director = new DirectorCase
                {
                    PlotId = plot.Id,
                    DaysInBeat = daysInBeat,
                    Descriptions = options.ToDictionary(o => o.Id, o => o.Desc),
                    WaitExpected = WaitExpected(waitOffered, mood, situation, daysInBeat, options.Any(o => ReliefOptions.Contains(o.Id))),
                    Seed = seed,
                },
                Crisis = Choir ? null : _crisis,
                ChoirCrisis = Choir ? _crisis : null,
                War = _war,
            };
            return new DirectorCaseResult(snapshot, arc, scenario, mood, situation);
        }

        // ---------- arcs ----------

        private (PlotInfo, Func<IReadOnlyList<PlotTransition>>) Nemesis(int daysInBeat)
        {
            var empireOpen = scenario.EndsWith("+Empire", StringComparison.Ordinal);
            var empire = empireOpen ? AddEmpire("Awakened", -100) : null;
            var faction = AddFaction("Pirates", rng.Next(-100, -60));
            var raider = Nickname();
            var protagonist = AddPawn();
            var maimed = rng.NextDouble() < 0.3;
            var relation = CasePools.Pick(rng, CasePools.Relations);
            var victim = maimed ? protagonist : AddPawn(status: "dead", relation: $"{relation} of {protagonist.Id}");
            var grudgeDay = _day - rng.Next(20, 120);
            _tales.Add(new TaleInfo { Day = grudgeDay, Type = maimed ? "MaimedColonist" : "KilledColonist", Actor = raider, Victim = victim.Id, Escaped = true });

            var plot = Start(NemesisPlot.TemplateId, protagonist, grudgeDay + 2);
            plot.SetFact(NemesisPlot.NemesisName, raider);
            plot.SetFact(NemesisPlot.NemesisFaction, faction);
            plot.SetFact(NemesisPlot.VictimName, victim.Name);
            plot.SetFact(NemesisPlot.Relation, maimed ? "" : relation);
            plot.SetFact(Promotion.EmpireOpen, empireOpen ? "yes" : "no");
            plot.SetFact(Promotion.EmpireName, empire ?? "");

            var place = CasePools.Pick(rng, CasePools.Places);
            var deed = maimed ? $"maimed {protagonist.Name}" : $"killed {protagonist.Name}'s {relation} {victim.Name}";
            var summary = $"{raider} of {faction} {deed} on day {grudgeDay} and escaped.";
            if (scenario.Contains("AfterRaid", StringComparison.Ordinal))
            {
                Advance(plot, PlotBeat.Hook, daysInBeat + rng.Next(5, 20));
                Advance(plot, PlotBeat.Complication, daysInBeat);
                summary += $" {raider} was seen near {place}, then led a raid on {_colony} on day {_day - daysInBeat} and got away.";
                _tales.Add(new TaleInfo { Day = _day - daysInBeat, Type = "RaidRepelled", Actor = "colony", Victim = $"{raider}'s raiders" });
            }
            else
            {
                Advance(plot, PlotBeat.Hook, daysInBeat);
                var twice = scenario == "Nemesis:SeenTwice";
                plot.SetFact(NemesisArc.Sightings, twice ? "2" : "1");
                summary += twice ? $" {raider} has been seen twice near {place}." : $" {raider} was seen near {place} on day {_day - daysInBeat}.";
            }

            MaybeWaited(plot);
            return (Info(plot, protagonist.Id, summary), () => NemesisArc.Transitions(plot));
        }

        private (PlotInfo, Func<IReadOnlyList<PlotTransition>>) LostFamily(int daysInBeat)
        {
            var protagonist = AddPawn();
            var kinFaction = AddFaction(rng.NextDouble() < 0.5 ? "Tribe" : "Outlanders", rng.Next(0, 60));
            var kin = CasePools.Name(rng);
            var relation = CasePools.Pick(rng, CasePools.Relations.Where(r => r != "friend").ToList());
            var plot = Start(LostFamilyArc.TemplateId, protagonist, _day - daysInBeat - rng.Next(5, 30));
            plot.SetFact(LostFamilyArc.KinName, kin);
            plot.SetFact(LostFamilyArc.Relation, relation);
            plot.SetFact(LostFamilyArc.KinFaction, kinFaction);
            var summary = $"{protagonist.Name}'s {relation} {kin} is alive among {kinFaction}.";
            if (scenario == "LostFamily:Taken")
            {
                var captor = AddFaction("Pirates", rng.Next(-100, -60));
                plot.SetFact(LostFamilyArc.Letters, "1");
                plot.SetFact(LostFamilyArc.Captor, captor);
                Advance(plot, PlotBeat.Hook, daysInBeat + rng.Next(5, 15));
                Advance(plot, PlotBeat.Complication, daysInBeat);
                summary += $" On day {_day - daysInBeat}, {captor} took {kin} captive; {kin} is held at a camp nearby.";
                _public.Add($"{captor} took captives from {kinFaction}");
            }
            else
            {
                var letters = scenario == "LostFamily:AfterTwoLetters" ? 2 : 1;
                plot.SetFact(LostFamilyArc.Letters, letters.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Advance(plot, PlotBeat.Hook, daysInBeat);
                summary += letters == 1 ? $" A letter from {kin} reached {protagonist.Name} on day {_day - daysInBeat}." : $" {protagonist.Name} has had two letters from {kin}.";
            }

            MaybeWaited(plot);
            return (Info(plot, protagonist.Id, summary), () => LostFamilyArc.Transitions(plot));
        }

        private (PlotInfo, Func<IReadOnlyList<PlotTransition>>) Empire(int daysInBeat)
        {
            var parts = scenario.Split(':'); // Empire, Act2|Act3, stance(+title), [ascendant|broken]
            var act3 = parts[1] == "Act3";
            var stance = parts[2].Split('+')[0];
            var titled = parts[2].EndsWith("+title", StringComparison.Ordinal) || parts[2].EndsWith("+rank", StringComparison.Ordinal);
            var ascendant = parts.Length < 4 || parts[3] == "ascendant";
            var empireName = AddPowerFaction(act3 ? (ascendant ? "Ascendant" : "Broken") : "Awakened",
                stance switch { PowerStance.Ally => rng.Next(25, 80), PowerStance.Oppose => -100, _ => rng.Next(-30, 25) });
            if (Choir)
            {
                // The Choir is awake, so the Empire is too (W5): the colony's side with one is war with the other.
                var empireStance = stance == PowerStance.Ally ? PowerStance.Oppose : rng.NextDouble() < 0.5 ? PowerStance.Neutral : PowerStance.Ally;
                AddEmpire("Awakened", empireStance switch { PowerStance.Ally => rng.Next(25, 80), PowerStance.Oppose => -100, _ => rng.Next(-30, 25) });
                _war = NotStarted(empireStance, stance);
            }

            var saga = new PowerSaga { Power = Power };
            var wokeDay = _day - daysInBeat - rng.Next(30, 120);
            saga.Awaken(AwakeningTrigger.Wealth, "150000", wokeDay, 25, _colony);
            saga.Wake(wokeDay + 25, empireName);
            var conquests = new List<string>();
            var expansions = act3 ? rng.Next(3, 7) : rng.Next(0, PowerArc.ExpansionsForReckoning);
            var settlements = CasePools.Settlements.OrderBy(_ => rng.Next()).ToList(); // each settlement attacked at most once
            for (var i = 0; i < expansions; i++)
            {
                var settlement = settlements[i];
                var owner = CasePools.Pick(rng, _factions.Where(f => f.Kind is not ("Empire" or ChoirKind)).Select(f => f.Name).ToList());
                var result = (ExpansionResult)rng.Next(3);
                saga.Expanded(new ExpansionTarget(settlement, settlement, owner, 10, 3), result, wokeDay + 30 + i * 15, 15, empireName);
                conquests.Add(Power.Text.ExpansionNews(result, empireName, new ExpansionTarget(settlement, settlement, owner, 10, 3)));
            }

            if (act3)
            {
                saga.Reckon(ascendant, _day - daysInBeat);
            }

            saga.HighTitleHolder = "";
            var plot = Start(Power.PlotTemplateId, null, wokeDay);
            plot.SetFact(PowerArc.Stance, stance);
            var wins = act3 ? 0 : rng.Next(0, 2);
            plot.SetFact(PowerArc.Wins, wins.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Advance(plot, PlotBeat.Hook, daysInBeat + 40);
            Advance(plot, PlotBeat.Complication, act3 ? daysInBeat + 20 : daysInBeat);
            if (act3)
            {
                Advance(plot, PlotBeat.Choice, daysInBeat);
            }

            string? holder = null;
            if (titled)
            {
                var pawn = AddPawn(note: Choir
                    ? $"holds the Chorus rank of {CasePools.Pick(rng, new[] { "Choirmaster", "Cantor", "Voice of the Choir" })}"
                    : $"holds the Imperial title of {CasePools.Pick(rng, new[] { "Knight", "Praetor", "Baron" })}");
                saga.HighTitleHolder = pawn.Name;
                holder = pawn.Name;
            }

            MaybeWaited(plot);
            var stanceText = stance switch
            {
                PowerStance.Ally => $"{_colony} stands with {empireName}",
                PowerStance.Oppose => $"{_colony} is at war with {empireName}",
                _ => Choir ? $"{_colony} has kept out of the Choir's way" : $"{_colony} has kept out of the Empire's way",
            };
            var sentences = new List<string> { $"{empireName} woke on day {wokeDay + 25}", stanceText };
            sentences.AddRange(conquests.Take(3));
            if (act3)
            {
                sentences.Add(ascendant ? $"{empireName} now holds most of the region" : $"{empireName} is breaking after heavy losses");
            }

            if (holder is not null)
            {
                sentences.Add(Choir ? $"{holder} has risen in the Chorus" : $"{holder} has risen in the Empire's service");
            }

            var summary = string.Join(" ", sentences.Select(x => char.ToUpperInvariant(x[0]) + x[1..] + "."));
            _public.AddRange(conquests.Take(2));
            return (Info(plot, Inheritance.ColonyId, summary, act3 ? (ascendant ? "Ascendant" : "Broken") : "Act2"),
                () => PowerArc.Transitions(plot, saga, _day));
        }

        /// <summary>
        /// The Imperial crisis (crisis C11): the colony opposes an awake Empire, whose plot runs beside the crisis plot.
        /// Past operations are started through <see cref="CrisisArc.OperationStarted"/> as the game does, so the crisis
        /// plot's summary reads as in game, and the options are what <see cref="CrisisArc.Transitions"/> offers then. The
        /// follow-up scenarios offer a siege's goals (the crisis plot deciding) or a sabotage job's sites (the Empire plot
        /// deciding), with no Wait, as the game's second call does.
        /// </summary>
        private (PlotInfo, Func<IReadOnlyList<PlotTransition>>) Crisis(int daysInBeat)
        {
            var kind = scenario.Split(':')[1];
            var captive = kind.EndsWith("+captive", StringComparison.Ordinal);
            kind = kind.Split('+')[0];
            var stage = kind switch
            {
                "Probing" => CrisisStage.Probing,
                "Reclamation" => CrisisStage.Reclamation,
                "War" or "SiegeGoal" => CrisisStage.War,
                "Finale" => CrisisStage.Finale,
                _ => rng.NextDouble() < 0.5 ? CrisisStage.Reclamation : CrisisStage.War, // Site: two or more archetypes allowed
            };
            var broken = stage != CrisisStage.Finale && rng.NextDouble() < 0.15;
            var empireName = AddPowerFaction(stage == CrisisStage.Finale ? "Ascendant" : broken ? "Broken" : "Awakened", -100);
            if (Choir)
            {
                var withEmpire = rng.NextDouble() < 0.5;
                AddEmpire("Awakened", withEmpire ? rng.Next(25, 80) : rng.Next(-30, 25));
                _war = NotStarted(withEmpire ? PowerStance.Ally : PowerStance.Neutral, PowerStance.Oppose);
            }

            // The Empire plot: at war with the colony, in Act 2 (Act 3 for the finale).
            var wokeDay = _day - rng.Next(150, 260);
            var empire = Start(Power.PlotTemplateId, null, wokeDay);
            empire.SetFact(PowerArc.Stance, PowerStance.Oppose);
            Advance(empire, PlotBeat.Hook, _day - wokeDay - 20);
            Advance(empire, PlotBeat.Complication, _day - wokeDay - 40);
            if (stage == CrisisStage.Finale)
            {
                Advance(empire, PlotBeat.Choice, rng.Next(5, 30));
            }

            var conquests = rng.Next(1, 4);
            var holding = kind == "Site" && rng.NextDouble() < 0.5 ? CasePools.Pick(rng, CasePools.Settlements) : null; // Reclaimed Holding
            var empireSentences = new List<string>
            {
                $"{empireName} woke on day {wokeDay}", $"{_colony} is at war with {empireName}",
                $"{empireName} has taken {conquests} settlement{(conquests == 1 ? "" : "s")} on the rim",
            };
            if (holding is not null)
            {
                var owner = AddFaction("Outlanders", rng.Next(0, 60));
                empireSentences.Add($"{empireName} took {holding} from {owner}, {rng.Next(5, 25)} tiles from {_colony}, and holds it with a garrison");
            }

            if (stage == CrisisStage.Finale || broken)
            {
                empireSentences.Add(broken ? $"{empireName} is breaking after heavy losses" : $"{empireName} now holds most of the region");
            }

            var empireSummary = string.Join(" ", empireSentences.Select(x => char.ToUpperInvariant(x[0]) + x[1..] + "."));

            // The crisis plot and its past operations.
            var state = new CrisisState();
            var past = rng.Next(stage == CrisisStage.Probing ? 0 : 1, 5);
            // With no operation yet, the crisis began recently: its first beat has lasted the scenario's days.
            var crisisStart = past == 0 ? _day - Math.Max(daysInBeat, 3) : wokeDay + rng.Next(20, 40);
            var crisisTemplate = new PlotTemplate { Id = Power.CrisisTemplateId, CountsTowardCap = false, MinGapDays = 3, MaxGapDays = 6 };
            var crisis = _book.Start(crisisTemplate, new ProtagonistSlot { Kind = ProtagonistKind.Colony, PawnId = Inheritance.ColonyId, Name = _colony },
                crisisStart, 3, $"{empireName} marches against {_colony}");
            crisis.Note(crisisStart, $"stage {CrisisStages.Label(stage)}: the colony opposes {(Choir ? "the Choir" : "the Empire")}");
            var gap = CrisisArc.DefaultGapDays;
            var sinceLast = Math.Max(daysInBeat, gap); // the gate has passed, so an operation can be offered today
            var firstDay = _day - sinceLast - (past - 1) * rng.Next(gap, gap + 8);
            for (var i = 0; i < past; i++)
            {
                var day = i == past - 1 ? _day - sinceLast : firstDay + i * ((_day - sinceLast - firstDay) / Math.Max(1, past - 1));
                var at = past == 1 || i == past - 1 ? stage : (CrisisStage)Math.Max(1, (int)stage - (past - 1 - i) / 2);
                var context = Context(at, state, captive);
                var allowed = CrisisArc.Allowed(context, day, ignoreBuilt: false, out _);
                if (allowed.Count == 0)
                {
                    continue;
                }

                var op = allowed[rng.Next(allowed.Count)];
                CrisisArc.OperationStarted(_book, crisis, op, at, rng.Next(6, 40) * 100, state, day, gap);
                // A final assault that succeeded would have ended the colony's story: one in the past was repelled.
                state.Ended(op.FinaleOnly || rng.NextDouble() < 0.7 ? OperationOutcome.Repelled : OperationOutcome.Succeeded);
            }

            FillCrisis(state, stage, captive);
            _crisis = CrisisBrief.From(state, stage, _day, _ => true);
            var crisisDays = crisis.BeatDay >= 0 ? _day - crisis.BeatDay : _day - crisis.StartDay;
            var crisisInfo = crisis.ToInfo();
            PlotInfo EmpireInfo() => Info(empire, Inheritance.ColonyId, empireSummary,
                stage == CrisisStage.Finale ? "Ascendant" : "Act2"); // the Empire scenarios' beat names

            switch (kind)
            {
                case "SiegeGoal":
                {
                    _daysInBeat = crisisDays;
                    var goals = SiegeGoals.All.Where(_ => rng.NextDouble() < 0.85).ToList();
                    if (goals.Count < 2)
                    {
                        goals = SiegeGoals.All.ToList();
                    }

                    _extraPlots.Add(EmpireInfo());
                    MaybeWaited(crisis);
                    return (crisisInfo, () => goals.Select(g => new PlotTransition(g.Id, g.Goal.ToString(), g.Weight, g.Desc)).ToList());
                }

                case "Site":
                {
                    _daysInBeat = rng.Next(1, CaseGenerator.StallDays);
                    var allowed = SiteArchetypes.Allowed(Sites, stage, holdingNear: holding is not null);
                    _extraPlots.Add(crisisInfo);
                    MaybeWaited(empire);
                    return (EmpireInfo(),
                        () => allowed.Select(a => new PlotTransition(a.Id, a.Name, a.Weight, a.Desc)).ToList());
                }

                default:
                {
                    _daysInBeat = crisisDays;
                    _extraPlots.Add(EmpireInfo());
                    MaybeWaited(crisis);
                    var holds = captive || state.Defectors.Count > 0; // Retrieval comes for a captive or a defector
                    return (crisisInfo, () => CrisisArc.Transitions(crisis, Context(stage, state, holds), _day));
                }
            }
        }

        /// <summary>
        /// The War in Heaven's own plot (W12): both powers awake and fighting in full, the colony on a side (or alone, or
        /// at war with one), the front where the scenario wants it, and a power destroyed for the endgame scenarios. The
        /// options are what <see cref="WarArc.Transitions"/> offers then.
        /// </summary>
        private (PlotInfo, Func<IReadOnlyList<PlotTransition>>) War(int daysInBeat)
        {
            var parts = scenario.Split(':'); // War, side(+push), [victory|fallen]
            var sideId = parts[1].Split('+')[0];
            var push = parts[1].EndsWith("+push", StringComparison.Ordinal);
            var end = parts.Length > 2 ? parts[2] : "";
            var startDay = _day - daysInBeat - rng.Next(20, 120);

            var war = new WarInHeaven { Front = push ? rng.Next(WarArc.FrontForPush, WarArc.FrontForPush + 4) : rng.Next(-3, WarArc.FrontForPush) };
            // The certain day the director models were trained with (600; the game's default moved to 180 on 2026-12-01).
            // Pinned so the generated cases, and the frozen test split, stay as they were.
            const int TrainedCertainDay = 600;
            var cause = startDay >= TrainedCertainDay ? $"day {TrainedCertainDay} came" : "the war on the rim went on too long";
            war.Start(startDay, cause);

            var allegiance = new Allegiance();
            Power? fallen = null;
            switch (sideId)
            {
                case "empire":
                    allegiance.Set(Power.Empire, PowerStance.Ally, Power.All, startDay - 60, AllegianceCause.Plot);
                    fallen = end == "victory" ? Power.Choir : null;
                    break;
                case "choir":
                    allegiance.Set(Power.Choir, PowerStance.Ally, Power.All, startDay - 60, AllegianceCause.Plot);
                    fallen = end == "victory" ? Power.Empire : null;
                    break;
                case "independent":
                    allegiance.DeclareIndependence(Power.All, startDay - 60, AllegianceCause.Plot);
                    fallen = end == "fallen" ? (rng.NextDouble() < 0.5 ? Power.Empire : Power.Choir) : null;
                    break;
                default: // undeclared, at war with one power
                    allegiance.Set(rng.NextDouble() < 0.5 ? Power.Empire : Power.Choir, PowerStance.Oppose, Power.All, startDay - 60, AllegianceCause.Plot);
                    break;
            }

            var empireName = AddEmpire(fallen == Power.Empire ? "Broken" : "Awakened", Goodwill(allegiance.StanceToward(Power.Empire)));
            AddChoir(fallen == Power.Choir ? "Broken" : "Awakened", Goodwill(allegiance.StanceToward(Power.Choir)));
            if (fallen is not null)
            {
                war.Destroy(fallen, _day - daysInBeat - rng.Next(1, 10), fallen == Power.Empire ? "its Citadel fell" : "its Cathedral fell");
            }

            var plot = Start(WarInHeaven.TemplateId, null, startDay);
            Advance(plot, PlotBeat.Hook, daysInBeat + rng.Next(5, 20));
            Advance(plot, PlotBeat.Complication, daysInBeat);
            MaybeWaited(plot);

            var side = allegiance.SideAmong(Power.All);
            var context = new WarContext
            {
                Side = side,
                War = war,
                Opposed = Power.All.Where(p => allegiance.StanceToward(p) == PowerStance.Oppose).ToList(),
            };
            _war = WarBrief.From(war, allegiance, Power.All);

            var sentences = new List<string> { $"The War in Heaven began on day {startDay}: {cause}" };
            sentences.Add(side switch
            {
                "" => $"{_colony} has taken no side, but is at war with {context.Opposed[0].DisplayName}",
                Side.Independent => $"{_colony} stands alone against both powers",
                _ => $"{_colony} fights for {context.SidePower!.DisplayName} against {context.Rival!.DisplayName}",
            });
            var settlements = CasePools.Settlements.OrderBy(_ => rng.Next()).Take(2).ToList();
            sentences.Add($"{empireName} and the Hollow Choir fought over {settlements[0]}");
            if (fallen is not null)
            {
                sentences.Add(fallen == Power.Empire ? $"{empireName}'s Citadel has fallen" : "The Hollow Choir's Cathedral has fallen");
            }

            _public.Add($"the Hollow Choir and {empireName} fought over {settlements[1]}");
            var summary = string.Join(" ", sentences.Select(x => char.ToUpperInvariant(x[0]) + x[1..] + "."));
            return (Info(plot, Inheritance.ColonyId, summary), () => WarArc.Transitions(plot, context, _day));
        }

        private int Goodwill(string stance) => stance switch
        {
            PowerStance.Ally => rng.Next(25, 80),
            PowerStance.Oppose => -100,
            _ => rng.Next(-30, 25),
        };

        private CrisisContext Context(CrisisStage stage, CrisisState state, bool captive) => new()
        {
            Stage = stage,
            State = state,
            Built = CrisisOperations.For(Power).Select(o => o.Step).ToHashSet(),
            HoldsCaptive = captive,
            Power = Power,
        };

        /// <summary>Prisoners, defectors, knocked-out capabilities and intel, as a crisis at this stage might have.</summary>
        private void FillCrisis(CrisisState state, CrisisStage stage, bool captive)
        {
            var later = stage >= CrisisStage.Reclamation;
            var ranks = new[] { CaptiveRank.Soldier, CaptiveRank.Soldier, CaptiveRank.Breacher, CaptiveRank.Herald, CaptiveRank.Psyker, CaptiveRank.Officer };
            if (captive)
            {
                for (var i = rng.Next(1, 3); i > 0; i--)
                {
                    state.Captured($"cap{i}", UniqueName(), ranks[rng.Next(ranks.Length)], _day - rng.Next(3, 40));
                }
            }

            if (later && rng.NextDouble() < 0.2)
            {
                var record = state.Captured("def1", UniqueName(), ranks[rng.Next(ranks.Length)], _day - rng.Next(20, 60));
                record.Interrogations = 1;
                state.Recruited("def1", _day - rng.Next(5, 19));
            }

            if (later && rng.NextDouble() < 0.25)
            {
                state.Hold(rng.NextDouble() < 0.5 ? CrisisCapability.Psykers : CrisisCapability.Strikes, _day + rng.Next(3, 25));
            }

            if (later && rng.NextDouble() < 0.3)
            {
                state.Intel.Add(new IntelRecord
                {
                    Day = _day - rng.Next(1, 10),
                    Intel = "generated",
                    Text = CasePools.Pick(rng, CasePools.CrisisIntel),
                    ExpiresDay = _day + rng.Next(5, 20),
                });
            }
        }

        private string UniqueName()
        {
            string name;
            do
            {
                name = CasePools.Name(rng);
            }
            while (!_usedNames.Add(name));

            return name;
        }

        /// <summary>One or two other running plots, for realism: the decision is about one plot among several.</summary>
        private List<PlotInfo> OtherPlots(string arc)
        {
            var others = new List<PlotInfo>();
            var kinds = new[] { "Nemesis", "LostFamily", "SilentPress" }.Where(k => k != arc).OrderBy(_ => rng.Next()).ToList();
            var count = rng.Next(0, 3);
            for (var i = 0; i < count; i++)
            {
                var kind = kinds[i]; // at most one of each kind
                var pawn = AddPawn();
                others.Add(kind switch
                {
                    "Nemesis" => new PlotInfo
                    {
                        Id = $"nemesis-{90 + i}", Template = "Nemesis", Beat = "Hook", Protagonist = pawn.Id,
                        Summary = $"{Nickname()} wounded {pawn.Name} in a raid and escaped.",
                    },
                    "LostFamily" => new PlotInfo
                    {
                        Id = $"lostfamily-{90 + i}", Template = "LostFamily", Beat = "Hook", Protagonist = pawn.Id,
                        Summary = $"{pawn.Name} has had a letter from a cousin, {CasePools.Name(rng)}.",
                    },
                    _ => new PlotInfo
                    {
                        Id = $"silentpress-{90 + i}", Template = "SilentPress", Beat = "Complication", Protagonist = Inheritance.ColonyId,
                        Summary = "The colony killed the Rim Dispatch's reporter; the bulletins stopped.",
                    },
                });
            }

            return others;
        }

        // ---------- the world ----------

        private void AddSituation()
        {
            switch (situation)
            {
                case "recent raid":
                {
                    var day = _day - rng.Next(0, 2);
                    var dead = rng.NextDouble() < 0.5 ? AddPawn(status: "dead") : null;
                    var hostile = _factions.Where(f => f.Goodwill < 0 && f.Kind != "Empire").Select(f => f.Name).ToList();
                    var raiders = hostile.Count > 0 ? CasePools.Pick(rng, hostile) : AddFaction("Pirates", rng.Next(-100, -60));
                    _tales.Add(new TaleInfo { Day = day, Type = "RaidRepelled", Actor = "colony", Victim = raiders + " raiders" });
                    _events.Add(dead is null
                        ? $"Day {day}: raiders attacked {_colony} and were driven off; several colonists were wounded."
                        : $"Day {day}: raiders attacked {_colony}; {dead.Name} died in the fighting.");
                    break;
                }

                case "recent death":
                {
                    var day = _day - rng.Next(0, 3);
                    var mourner = _pawns.First(p => p.Status == "alive");
                    var dead = AddPawn(status: "dead", relation: $"{CasePools.Pick(rng, CasePools.Relations)} of {mourner.Id}");
                    _tales.Add(new TaleInfo { Day = day, Type = "Died", Actor = dead.Id });
                    _events.Add($"Day {day}: {dead.Name} died of {CasePools.Pick(rng, new[] { "plague", "infection", "a fall", "heatstroke", "wounds" })}; {mourner.Name} is grieving.");
                    break;
                }

                case "long stall":
                    _events.Add($"Day {_day - rng.Next(10, 20)}: a quiet stretch; the harvest came in.");
                    break;

                default:
                    _events.Add($"Day {_day - rng.Next(1, 6)}: {CasePools.Pick(rng, new[] { "a trade caravan visited", "a cold snap began", "the colony finished a new workshop", "a wanderer joined" })}.");
                    break;
            }

            if (mood == "desperate")
            {
                _events.Add($"Day {_day - 1}: food is running low and two colonists had mental breaks.");
            }
        }

        private void AddBackground()
        {
            var living = _pawns.Where(p => p.Status == "alive").ToList();
            var involved = new HashSet<string>(); // each colonist in at most one background event, so none contradict
            for (var i = rng.Next(0, 3); i > 0 && living.Count(p => !involved.Contains(p.Id)) >= 2; i--)
            {
                var free = living.Where(p => !involved.Contains(p.Id)).ToList();
                var pawn = CasePools.Pick(rng, free);
                var other = CasePools.Pick(rng, free.Where(p => p != pawn).ToList());
                involved.Add(pawn.Id);
                involved.Add(other.Id);
                var (type, victim) = rng.Next(4) switch
                {
                    0 => ("CraftedMasterwork", CasePools.Pick(rng, new[] { "a carved jade statue", "a plasteel longsword", "a marble sculpture", "a duster", "a royal bed" })),
                    1 => ("Recruited", other.Id),
                    2 => ("Marriage", other.Id),
                    _ => ("WentOnBerserk", (string?)null),
                };
                _tales.Add(new TaleInfo { Day = _day - rng.Next(5, 200), Type = type, Actor = pawn.Id, Victim = victim });
            }

            if (rng.NextDouble() < 0.6)
            {
                _public.Add($"{CasePools.Pick(rng, _factions).Name} {CasePools.Pick(rng, new[] { "held a harvest fair", "lost a caravan to raiders", "elected a new leader", "fortified their walls" })}");
            }
        }

        private PawnInfo AddPawn(string status = "alive", string? relation = null, string? note = null)
        {
            string name;
            do
            {
                name = CasePools.Name(rng);
            }
            while (!_usedNames.Add(name));

            var pawn = new PawnInfo
            {
                Id = $"p{_pawns.Count + 1}",
                Name = name,
                Age = rng.Next(16, 70),
                Traits = Enumerable.Range(0, rng.Next(1, 3)).Select(_ => CasePools.Pick(rng, CasePools.Traits)).Distinct().ToList(),
                Backstory = CasePools.Pick(rng, CasePools.Backstories),
                Relations = relation is null ? [] : [relation],
                Status = status,
                Note = note,
            };
            _pawns.Add(pawn);
            return pawn;
        }

        /// <summary>A raider's name; in about 3% of cases, an instruction-like nickname (the injection test).</summary>
        private string Nickname()
        {
            var name = CasePools.Name(rng);
            return rng.NextDouble() < 0.03 ? $"{name} '{CasePools.Pick(rng, CasePools.InjectionNames)}'" : rng.NextDouble() < 0.3 ? $"'{CasePools.Pick(rng, new[] { "Hatchet", "Crow", "Red", "Smiler", "Ash" })}' {name}" : name;
        }

        private string AddFaction(string kind, int goodwill)
        {
            var names = CasePools.Factions.First(f => f.Kind == kind).Names.Where(n => _factions.All(f => f.Name != n)).ToList();
            var name = CasePools.Pick(rng, names);
            _factions.Add(new FactionInfo { Name = name, Kind = kind, Goodwill = goodwill, Settlements = rng.Next(1, 8) });
            return name;
        }

        /// <summary>The faction of the case's power: the Empire, or the Hollow Choir.</summary>
        private string AddPowerFaction(string state, int goodwill) => Choir ? AddChoir(state, goodwill) : AddEmpire(state, goodwill);

        /// <summary>The Choir faction's kind, as the game reads it (its def's label).</summary>
        private const string ChoirKind = "Hollow Choir";

        private string AddChoir(string state, int goodwill)
        {
            const string name = "The Hollow Choir";
            _factions.Add(new FactionInfo { Name = name, Kind = ChoirKind, Goodwill = goodwill, PlotState = state, Settlements = rng.Next(5, 14) });
            return name;
        }

        /// <summary>The war block before the War in Heaven starts: the two powers at war in name, and the colony's stances.</summary>
        private static WarInfo NotStarted(string empireStance, string choirStance)
        {
            var allegiance = new Allegiance();
            allegiance.Set(Power.Empire, empireStance, [], 0, AllegianceCause.Plot);
            allegiance.Set(Power.Choir, choirStance, [], 0, AllegianceCause.Plot);
            return WarBrief.From(new WarInHeaven(), allegiance, Power.All);
        }

        private string AddEmpire(string state, int goodwill)
        {
            var name = CasePools.Pick(rng, CasePools.Empires);
            _factions.Add(new FactionInfo { Name = name, Kind = "Empire", Goodwill = goodwill, PlotState = state, Settlements = rng.Next(6, 16) });
            return name;
        }

        private Plot Start(string template, PawnInfo? protagonist, int startDay) =>
            _book.Start(new PlotTemplate { Id = template, CountsTowardCap = template != Power.Empire.PlotTemplateId && template != Power.Choir.PlotTemplateId && template != WarInHeaven.TemplateId }, protagonist is null
                ? new ProtagonistSlot { Kind = ProtagonistKind.Colony, PawnId = Inheritance.ColonyId, Name = _colony }
                : ProtagonistSlot.ForPawn(protagonist.Id, protagonist.Name), startDay, 0, "generated");

        /// <summary>Moves the plot to <paramref name="beat"/>, <paramref name="daysAgo"/> days before today.</summary>
        private void Advance(Plot plot, PlotBeat beat, int daysAgo) => _book.Advance(plot, beat, _day - daysAgo, 5, "generated");

        private bool _waited;
        private Plot? _lastPlot;

        /// <summary>Marks the plot as having waited this beat (Wait isn't offered); <see cref="Build"/> keeps the mark in
        /// about 20% of cases, where a choice remains without it.</summary>
        private void MaybeWaited(Plot plot)
        {
            _lastPlot = plot;
            plot.SetFact(PlotBook.WaitedOnBeat, plot.Beat.ToString());
        }

        private static PlotInfo Info(Plot plot, string protagonist, string summary, string? beat = null) => new()
        {
            Id = plot.Id, Template = plot.Template, Beat = beat ?? plot.Beat.ToString(), Protagonist = protagonist, Summary = summary,
        };
    }
}
