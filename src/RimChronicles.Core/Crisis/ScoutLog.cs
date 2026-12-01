namespace RimChronicles.Core.Crisis;

/// <summary>
/// What a probing raid's scouts saw (scouting rework, 2026-12-01): each scout's own sightings of the colony's doors and
/// traps, and which scouts got off the map alive. Only what a scout who got away saw reaches the power's report
/// (<see cref="CrisisState.Learned"/>, <see cref="CrisisState.LearnedDefences"/>): kill the whole probe and it learns
/// nothing. Scouts are pawn ids; cells are map cells. Kept as plain lists so the operation's lord can save them as they are.
/// </summary>
public sealed class ScoutLog
{
    public const int Door = 0;
    public const int Trap = 1;

    /// <summary>One sighting per index: scout <c>Scouts[i]</c> saw a <c>Kinds[i]</c> (<see cref="Door"/> or
    /// <see cref="Trap"/>) at (<c>Xs[i]</c>, <c>Zs[i]</c>).</summary>
    public List<int> Scouts = [];

    public List<int> Xs = [];
    public List<int> Zs = [];

    /// <summary>What each sighting is. Older saves have none: their sightings are doors.</summary>
    public List<int> Kinds = [];

    /// <summary>Scouts who left the map alive (walked off, or were carried off by a comrade).</summary>
    public List<int> Escaped = [];

    /// <summary>Records that <paramref name="scout"/> saw a door (or a trap) at (<paramref name="x"/>,
    /// <paramref name="z"/>); false if it had already.</summary>
    public bool Saw(int scout, int x, int z, int kind = Door)
    {
        for (var i = 0; i < Scouts.Count; i++)
        {
            if (Scouts[i] == scout && Xs[i] == x && Zs[i] == z && KindAt(i) == kind)
            {
                return false;
            }
        }

        Scouts.Add(scout);
        Xs.Add(x);
        Zs.Add(z);
        Kinds.Add(kind);
        return true;
    }

    /// <summary>Records that <paramref name="scout"/> got off the map alive.</summary>
    public void GotAway(int scout)
    {
        if (!Escaped.Contains(scout))
        {
            Escaped.Add(scout);
        }
    }

    /// <summary>The doors any scout saw, each once.</summary>
    public IEnumerable<(int X, int Z)> Seen => Of(Door).Select(i => (Xs[i], Zs[i])).Distinct();

    /// <summary>The traps any scout saw, each once.</summary>
    public IEnumerable<(int X, int Z)> SeenTraps => Of(Trap).Select(i => (Xs[i], Zs[i])).Distinct();

    /// <summary>How many doors and traps <paramref name="scout"/> saw.</summary>
    public int SeenBy(int scout) => Indices().Count(i => Scouts[i] == scout);

    /// <summary>What the power learns: the doors seen by scouts who got away, each once, nearest the probe's staging
    /// point first, at most <see cref="CrisisState.MaxEntrances"/>. Empty if no one who saw a door escaped.</summary>
    public List<(int X, int Z)> Report(int stagingX, int stagingZ) => Escapees(Door, stagingX, stagingZ, CrisisState.MaxEntrances);

    /// <summary>The traps seen by scouts who got away, nearest the staging point first, at most
    /// <see cref="CrisisState.MaxTraps"/>.</summary>
    public List<(int X, int Z)> TrapReport(int stagingX, int stagingZ) => Escapees(Trap, stagingX, stagingZ, CrisisState.MaxTraps);

    /// <summary>Drops rows a bad load left uneven; sightings from before traps were noted are doors.</summary>
    public void Repair()
    {
        Scouts ??= [];
        Xs ??= [];
        Zs ??= [];
        Kinds ??= [];
        Escaped ??= [];
        var n = Math.Min(Scouts.Count, Math.Min(Xs.Count, Zs.Count));
        Scouts = Scouts.Take(n).ToList();
        Xs = Xs.Take(n).ToList();
        Zs = Zs.Take(n).ToList();
        Kinds = Kinds.Take(n).Concat(Enumerable.Repeat(Door, Math.Max(0, n - Kinds.Count))).ToList();
    }

    private List<(int X, int Z)> Escapees(int kind, int stagingX, int stagingZ, int max) =>
        Of(kind).Where(i => Escaped.Contains(Scouts[i]))
            .Select(i => (X: Xs[i], Z: Zs[i]))
            .Distinct()
            .OrderBy(c => (c.X - stagingX) * (c.X - stagingX) + (c.Z - stagingZ) * (c.Z - stagingZ))
            .ThenBy(c => c.X).ThenBy(c => c.Z)
            .Take(max)
            .ToList();

    private int KindAt(int i) => i < Kinds.Count ? Kinds[i] : Door;

    private IEnumerable<int> Of(int kind) => Indices().Where(i => KindAt(i) == kind);

    private IEnumerable<int> Indices() => Enumerable.Range(0, Math.Min(Scouts.Count, Math.Min(Xs.Count, Zs.Count)));
}

/// <summary>When the way in counts as a kill box (scouting rework, 2026-12-01): a corridor lined with traps, or a
/// route that winds far longer than the straight line to the colony.</summary>
public static class KillBoxRules
{
    /// <summary>This many traps seen by escaped scouts make a kill box.</summary>
    public const int MinTraps = 3;

    /// <summary>A walk this many cells longer than the straight line…</summary>
    public const int MinExtraCells = 40;

    /// <summary>…and at least this many times as long makes a kill box (a snaking corridor).</summary>
    public const float MinDetour = 1.4f;

    /// <param name="traps">Traps the escaped scouts saw.</param>
    /// <param name="pathCells">The walk from the probe's entry to the colony's centre, through the doors, in cells; -1
    /// if there's none.</param>
    /// <param name="straight">The straight-line distance between the same two points.</param>
    public static bool IsKillBox(int traps, int pathCells, float straight) =>
        traps >= MinTraps || (pathCells >= 0 && pathCells - straight >= MinExtraCells && pathCells >= straight * MinDetour);
}

/// <summary>How a probe ended, for its letter.</summary>
public enum ScoutOutcome
{
    /// <summary>Scouts got away with doors or traps: the next fights are planned around them.</summary>
    Reported,

    /// <summary>Scouts got away, but none of them had seen a door or a trap.</summary>
    SawNothing,

    /// <summary>No scout got away: nothing learned.</summary>
    NoneEscaped,
}

/// <summary>The letter at the end of a probe (template text; no model).</summary>
public static class ScoutText
{
    public static ScoutOutcome Outcome(int escaped, int learned) =>
        escaped == 0 ? ScoutOutcome.NoneEscaped : learned == 0 ? ScoutOutcome.SawNothing : ScoutOutcome.Reported;

    /// <param name="choir">The Hollow Choir's probing swarm, else the Empire's probing raid.</param>
    /// <param name="escaped">Scouts who got off the map alive.</param>
    /// <param name="doors">Doors in the new report.</param>
    /// <param name="traps">Traps in the new report.</param>
    /// <param name="killBox">The new report says the way in is a kill box.</param>
    /// <param name="lastReportDay">The day of the report the power already had, or -1.</param>
    public static (string Label, string Text) Letter(bool choir, int escaped, int doors, int traps, bool killBox, int lastReportDay)
    {
        var who = choir ? "the Hollow Choir" : "the Empire";
        var probe = choir ? "probing swarm" : "probing raid";
        var scouts = choir ? "mechanitors and mechs" : "scouts";
        var older = lastReportDay >= 0
            ? $" Its sieges still have the report from day {lastReportDay} to go on."
            : " Its sieges will have to guess where the way in is.";
        var one = traps == 1;
        return Outcome(escaped, doors + traps) switch
        {
            ScoutOutcome.Reported => (killBox ? "They found the kill box" : choir ? "The Choir has your doors" : "Scouts got away",
                $"{Escapers(escaped, choir)} from {who}'s {probe} got away, having seen {Seen(doors, traps)} up close."
                + (doors > 0 ? "\n\nIts next siege will be planned around the doors: the camp will face the way in." : "")
                + (traps > 0
                    ? $"\n\nIts troops now know {(one ? "that trap" : "those traps")}: they will step around {(one ? "it" : "them")} "
                        + $"and never set {(one ? "it" : "them")} off. Traps they haven't seen still work."
                    : "")
                + (killBox ? "\n\n" + KillBoxWarning(choir) : "")
                + "\n\nMoving the doors and traps they saw spoils the report."),
            ScoutOutcome.SawNothing => ("Scouts saw nothing",
                $"{Capital(who)}'s {probe} got away, but none of its {scouts} came close enough to see a way in.{older}"),
            _ => ("No scouts got away",
                $"None of {who}'s {probe} got away. What its {scouts} saw of your defences went no further.{older}"),
        };
    }

    /// <summary>What a kill box on the report means for the fights to come.</summary>
    public static string KillBoxWarning(bool choir) => choir
        ? "They saw that the way in is a kill box. The Choir won't walk it: its cluster drops will aim at the traps and at "
            + "the wall between its camp and your colony."
        : "They saw that the way in is a kill box. The Empire won't walk it: its next assaults will come through the walls, "
            + "and its sieges will shell the traps and the wall they mean to break.";

    private static string Seen(int doors, int traps)
    {
        var parts = new List<string>();
        if (doors > 0)
        {
            parts.Add(doors == 1 ? "one of your doors" : $"{doors} of your doors");
        }

        if (traps > 0)
        {
            parts.Add(traps == 1 ? "one of your traps" : $"{traps} of your traps");
        }

        return string.Join(" and ", parts);
    }

    private static string Escapers(int n, bool choir) => (n, choir) switch
    {
        (1, true) => "One machine",
        (1, false) => "One scout",
        (_, true) => $"{n} machines",
        _ => $"{n} scouts",
    };

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
