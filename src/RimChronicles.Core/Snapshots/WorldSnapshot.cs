namespace RimChronicles.Core.Snapshots;

/// <summary>
/// One moment in a colony's game: the single input type for everything above the engine adapter.
/// Hand-written for the Stage 0 harness, later exported from real saves. The JSON contract is
/// harness/schema/snapshot.schema.json.
/// </summary>
public sealed record WorldSnapshot
{
    public int SchemaVersion { get; init; } = 1;
    public required string Id { get; init; }

    /// <summary>Days since the game started.</summary>
    public required int Day { get; init; }

    /// <summary>The quadrum name, e.g. "Aprimay".</summary>
    public required string Season { get; init; }

    public required int Year { get; init; }
    public required ColonyInfo Colony { get; init; }

    /// <summary>Notable colonists (may be fewer than the population).</summary>
    public IReadOnlyList<PawnInfo> Pawns { get; init; } = [];

    /// <summary>Tale-system records worth a story, oldest first.</summary>
    public IReadOnlyList<TaleInfo> Tales { get; init; } = [];

    public IReadOnlyList<FactionInfo> Factions { get; init; } = [];
    public IReadOnlyList<PlotInfo> ActivePlots { get; init; } = [];

    /// <summary>Colony events, oldest first. Not known to the reporter.</summary>
    public IReadOnlyList<string> RecentEvents { get; init; } = [];

    /// <summary>World events anyone on the rim could hear about, oldest first. The reporter's sources.</summary>
    public IReadOnlyList<string> PublicEvents { get; init; } = [];

    /// <summary>Public news the reporter's earlier bulletins already covered: entries of <see cref="PublicEvents"/>
    /// or a plot's public hint, word for word. In the game the mod records what each bulletin used.</summary>
    public IReadOnlyList<string> ReportedEvents { get; init; } = [];

    /// <summary>The director's legal options right now. Always includes "Wait".</summary>
    public IReadOnlyList<string> AllowedTransitions { get; init; } = [];

    /// <summary>The reporter's last bulletins, oldest first (at most two are used).</summary>
    public IReadOnlyList<string> PreviousBulletins { get; init; } = [];

    public ReporterInfo? Reporter { get; init; }

    /// <summary>An inheritance case for the handoff task, when the snapshot has one.</summary>
    public HandoffCase? Handoff { get; init; }

    /// <summary>A plot letter to write (the plot-letter task), or null.</summary>
    public PlotLetterCase? PlotLetter { get; init; }

    /// <summary>An epilogue to write (the epilogue task, Stage 5 M5), or null.</summary>
    public EpilogueCase? Epilogue { get; init; }

    /// <summary>The colony's fall, for its eulogy (video plan V3); null in other snapshots.</summary>
    public EulogyCase? Eulogy { get; init; }

    /// <summary>The director's decision (prompt v2): which plot decides, and what each allowed option would do.</summary>
    public DirectorCase? Director { get; init; }

    /// <summary>The Imperial crisis against the colony (crisis C11), or null when there is none or the director model
    /// wasn't trained on it. Only the director's summary shows it.</summary>
    public CrisisInfo? Crisis { get; init; }

    /// <summary>The Hollow Choir's crisis against the colony (War in Heaven W12), or null when there is none or the director
    /// model wasn't trained on the War in Heaven. Only the director's summary shows it.</summary>
    public CrisisInfo? ChoirCrisis { get; init; }

    /// <summary>The War in Heaven and the colony's side (War in Heaven W12), or null before the Hollow Choir exists or when
    /// the director model wasn't trained on it. Only the director's summary shows it.</summary>
    public WarInfo? War { get; init; }
}

/// <summary>The War in Heaven as the director sees it (War in Heaven tech spec §7).</summary>
public sealed record WarInfo
{
    /// <summary>True once the War in Heaven has begun; before, the two powers are at war in name only.</summary>
    public bool Started { get; init; }

    public int StartDay { get; init; } = -1;

    /// <summary>"empire", "choir", "independent" or "" (undeclared).</summary>
    public string Side { get; init; } = "";

    /// <summary>The colony's stance toward each power: "ally", "oppose" or "neutral".</summary>
    public string EmpireStance { get; init; } = "neutral";

    public string ChoirStance { get; init; } = "neutral";

    /// <summary>The colony's side's standing in the war (+ winning, - losing).</summary>
    public int Front { get; init; }

    /// <summary>Powers destroyed ("empire", "choir").</summary>
    public IReadOnlyList<string> Destroyed { get; init; } = [];
}

/// <summary>The Imperial crisis as the director sees it (crisis tech spec §5).</summary>
public sealed record CrisisInfo
{
    /// <summary>"Probing", "Reclamation", "War" or "Finale".</summary>
    public required string Stage { get; init; }

    /// <summary>The latest operations against the colony, oldest first.</summary>
    public IReadOnlyList<CrisisOperationInfo> Operations { get; init; } = [];

    /// <summary>Imperial capabilities the colony has knocked out for now.</summary>
    public IReadOnlyList<CrisisHoldInfo> Disabled { get; init; } = [];

    /// <summary>Imperials the colony holds prisoner now.</summary>
    public IReadOnlyList<CrisisPersonInfo> Captives { get; init; } = [];

    /// <summary>Imperials who joined the colony after interrogation and are still in it.</summary>
    public IReadOnlyList<CrisisPersonInfo> Defectors { get; init; } = [];

    /// <summary>What the colony has learned that still holds, oldest first.</summary>
    public IReadOnlyList<string> Intel { get; init; } = [];
}

public sealed record CrisisOperationInfo
{
    public required int Day { get; init; }

    /// <summary>The operation's step, e.g. "Breach".</summary>
    public required string Operation { get; init; }

    /// <summary>"running", "repelled", "succeeded" or "aborted".</summary>
    public required string Outcome { get; init; }
}

public sealed record CrisisHoldInfo
{
    /// <summary>"psykers" or "strikes".</summary>
    public required string Capability { get; init; }

    public required int UntilDay { get; init; }
}

public sealed record CrisisPersonInfo
{
    public required string Name { get; init; }

    /// <summary>"soldier", "breacher", "herald", "psyker" or "officer".</summary>
    public required string Rank { get; init; }
}

public sealed record ColonyInfo
{
    public required string Name { get; init; }
    public required int Wealth { get; init; }
    public required int Population { get; init; }

    /// <summary>"content", "strained" or "desperate".</summary>
    public required string Mood { get; init; }
}

public sealed record PawnInfo
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int Age { get; init; }
    public IReadOnlyList<string> Traits { get; init; } = [];
    public string? Backstory { get; init; }

    /// <summary>Plain phrases that may name other pawns by id, e.g. "spouse of p5".</summary>
    public IReadOnlyList<string> Relations { get; init; } = [];

    public string? IdeoRole { get; init; }

    /// <summary>"alive", "dead", "captured" or "left".</summary>
    public string Status { get; init; } = "alive";

    /// <summary>Optional one-line description, e.g. "the colony's only doctor".</summary>
    public string? Note { get; init; }
}

public sealed record TaleInfo
{
    public required int Day { get; init; }

    /// <summary>Tale type, e.g. "KilledColonist".</summary>
    public required string Type { get; init; }

    /// <summary>Who did it: a pawn id or an outsider's name.</summary>
    public required string Actor { get; init; }

    /// <summary>Who it happened to: a pawn id or a name.</summary>
    public string? Victim { get; init; }

    public bool? Escaped { get; init; }
}

public sealed record FactionInfo
{
    public required string Name { get; init; }

    /// <summary>e.g. "Empire", "Pirates", "Outlanders", "Tribe".</summary>
    public string? Kind { get; init; }

    /// <summary>Goodwill toward the colony, -100 to 100.</summary>
    public required int Goodwill { get; init; }

    /// <summary>The Empire's major-plot state, for the Empire faction only.</summary>
    public string? PlotState { get; init; }

    public required int Settlements { get; init; }
    public IReadOnlyList<string> AtWarWith { get; init; } = [];
}

public sealed record PlotInfo
{
    public required string Id { get; init; }

    /// <summary>e.g. "Nemesis", "LostFamily", "AwakenedEmpire".</summary>
    public required string Template { get; init; }

    /// <summary>"Hook", "Complication", "Choice" or "Resolution" (or an Empire act/state).</summary>
    public required string Beat { get; init; }

    /// <summary>Protagonist pawn id, or "colony" for a collective plot.</summary>
    public required string Protagonist { get; init; }

    /// <summary>What the plot is about so far, for the director.</summary>
    public string? Summary { get; init; }

    /// <summary>The part of the plot that has become public, if any (the reporter may use it).</summary>
    public string? PublicHint { get; init; }
}

public sealed record ReporterInfo
{
    public required string Name { get; init; }
    public required string Outlet { get; init; }
    public required string Persona { get; init; }
}

/// <summary>A dead protagonist and the heir who takes up their plot.</summary>
public sealed record HandoffCase
{
    public required string DeadPawn { get; init; }
    public required string Heir { get; init; }

    /// <summary>What the heir was to the dead pawn, e.g. "wife", "daughter", "closest friend".</summary>
    public required string Relation { get; init; }

    public required string PlotSummary { get; init; }
}

/// <summary>One plot letter: which arc and beat, and the facts it may use (Stage 3 M3b).</summary>
public sealed record PlotLetterCase
{
    /// <summary>The arc, e.g. "Nemesis".</summary>
    public required string Template { get; init; }

    /// <summary>The beat's step, e.g. "Sighting", "Raid", "Choice", "SecondRaid" or "Ending:KilledByColony".</summary>
    public required string Step { get; init; }

    public required string Protagonist { get; init; }

    /// <summary>The plot's facts by key (nemesisName, nemesisFaction, victimName, relation, grievance, part, place,
    /// bountyCost).</summary>
    public IReadOnlyDictionary<string, string> Facts { get; init; } = new Dictionary<string, string>();
}

/// <summary>The end of the major plot, for its epilogue (Stage 5 M5): which ending, and the colonists who mattered.</summary>
public sealed record EpilogueCase
{
    /// <summary>"Resistance", "Imperial" or "Independence"; since War in Heaven W11 also "Choral", "Silenced" and
    /// "IndependenceTotal".</summary>
    public required string Ending { get; init; }

    /// <summary>The power the story ended with (the Empire's or the Hollow Choir's name; for total independence, the
    /// Empire's).</summary>
    public required string Empire { get; init; }

    /// <summary>The other power, when the story ended in the War in Heaven (W11): the one destroyed, or for total
    /// independence the Hollow Choir. Null for an ending outside the war.</summary>
    public string? Rival { get; init; }

    /// <summary>The colony's last stance toward the Empire: "ally", "oppose" or "neutral".</summary>
    public string Stance { get; init; } = "neutral";

    /// <summary>Up to four colonists, most important first.</summary>
    public IReadOnlyList<EpiloguePerson> People { get; init; } = [];

    /// <summary>Plain sentences of what happened in the story, oldest first.</summary>
    public IReadOnlyList<string> Events { get; init; } = [];
}

/// <summary>The colony's fall, for its eulogy (video plan V3): which fall card, who did it, and the colonists who
/// mattered. The eulogy is the fall's epilogue.</summary>
public sealed record EulogyCase
{
    /// <summary>The fall's ending card: <c>fallen-empire</c>, <c>fallen-choir</c>, <c>fallen-nemesis</c>,
    /// <c>fallen-raid</c>, <c>fallen-captured</c> or <c>fallen-rim</c>.</summary>
    public required string Card { get; init; }

    /// <summary>The faction behind the fall (the Empire's or the Choir's name, the raiders' or the captors'); null for
    /// a fall to the rim.</summary>
    public string? Enemy { get; init; }

    /// <summary>The nemesis's name, for <c>fallen-nemesis</c>.</summary>
    public string? Nemesis { get; init; }

    /// <summary>For <c>fallen-choir</c>: the last colonists were converted, not killed.</summary>
    public bool Converted { get; init; }

    /// <summary>For <c>fallen-rim</c>: hunger, cold, heat, disease, animals, mental, accident or unknown.</summary>
    public string Cause { get; init; } = "unknown";

    /// <summary>Up to four colonists, most important first.</summary>
    public IReadOnlyList<EpiloguePerson> People { get; init; } = [];

    /// <summary>Plain sentences of what happened, oldest first.</summary>
    public IReadOnlyList<string> Events { get; init; } = [];
}

public sealed record EpiloguePerson
{
    public required string Name { get; init; }

    /// <summary>"he", "she" or "they".</summary>
    public string Pronoun { get; init; } = "they";

    /// <summary>What they did in the story, as a plain phrase ("led the defence of Marrow Hold").</summary>
    public required string Deed { get; init; }

    public bool Dead { get; init; }
}

/// <summary>The director's decision for one plot (director prompt v2; the training cases build on it).</summary>
public sealed record DirectorCase
{
    /// <summary>The plot whose beat is due, as in <see cref="WorldSnapshot.ActivePlots"/>.</summary>
    public string? PlotId { get; init; }

    /// <summary>Days since the plot's current beat fired (since it started, before its first beat).</summary>
    public int? DaysInBeat { get; init; }

    /// <summary>What each allowed option would do, by option id. Options missing here are shown as bare ids.</summary>
    public IReadOnlyDictionary<string, string> Descriptions { get; init; } = new Dictionary<string, string>();

    /// <summary>Training cases only: whether waiting is the right call by construction (true, false), or open (null).</summary>
    public bool? WaitExpected { get; init; }

    /// <summary>Training cases only: the generator seed this case came from.</summary>
    public int? Seed { get; init; }
}
