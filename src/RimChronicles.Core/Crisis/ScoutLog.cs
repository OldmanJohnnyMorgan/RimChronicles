namespace RimChronicles.Core.Crisis;

/// <summary>
/// What a probing raid's scouts saw (scouting rework, 2026-12-01): each scout's own sightings of the colony's doors,
/// and which scouts got off the map alive. Only doors seen by a scout who got away reach the power's report
/// (<see cref="CrisisState.Learned"/>): kill the whole probe and it learns nothing. Scouts are pawn ids; cells are map
/// cells. Kept as plain lists so the operation's lord can save them as they are.
/// </summary>
public sealed class ScoutLog
{
    /// <summary>One sighting per index: scout <c>Scouts[i]</c> saw a door at (<c>Xs[i]</c>, <c>Zs[i]</c>).</summary>
    public List<int> Scouts = [];

    public List<int> Xs = [];
    public List<int> Zs = [];

    /// <summary>Scouts who left the map alive (walked off, or were carried off by a comrade).</summary>
    public List<int> Escaped = [];

    /// <summary>Records that <paramref name="scout"/> saw a door at (<paramref name="x"/>, <paramref name="z"/>);
    /// false if it had already.</summary>
    public bool Saw(int scout, int x, int z)
    {
        for (var i = 0; i < Scouts.Count; i++)
        {
            if (Scouts[i] == scout && Xs[i] == x && Zs[i] == z)
            {
                return false;
            }
        }

        Scouts.Add(scout);
        Xs.Add(x);
        Zs.Add(z);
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
    public IEnumerable<(int X, int Z)> Seen => Indices().Select(i => (Xs[i], Zs[i])).Distinct();

    /// <summary>How many doors <paramref name="scout"/> saw.</summary>
    public int SeenBy(int scout) => Indices().Count(i => Scouts[i] == scout);

    /// <summary>What the power learns: the doors seen by scouts who got away, each once, nearest the probe's staging
    /// point first, at most <see cref="CrisisState.MaxEntrances"/>. Empty if no one who saw a door escaped.</summary>
    public List<(int X, int Z)> Report(int stagingX, int stagingZ) =>
        Indices().Where(i => Escaped.Contains(Scouts[i]))
            .Select(i => (X: Xs[i], Z: Zs[i]))
            .Distinct()
            .OrderBy(c => (c.X - stagingX) * (c.X - stagingX) + (c.Z - stagingZ) * (c.Z - stagingZ))
            .ThenBy(c => c.X).ThenBy(c => c.Z)
            .Take(CrisisState.MaxEntrances)
            .ToList();

    /// <summary>Drops rows a bad load left uneven.</summary>
    public void Repair()
    {
        Scouts ??= [];
        Xs ??= [];
        Zs ??= [];
        Escaped ??= [];
        var n = Math.Min(Scouts.Count, Math.Min(Xs.Count, Zs.Count));
        Scouts = Scouts.Take(n).ToList();
        Xs = Xs.Take(n).ToList();
        Zs = Zs.Take(n).ToList();
    }

    private IEnumerable<int> Indices() => Enumerable.Range(0, Math.Min(Scouts.Count, Math.Min(Xs.Count, Zs.Count)));
}

/// <summary>How a probe ended, for its letter.</summary>
public enum ScoutOutcome
{
    /// <summary>Scouts got away with doors: the next siege is planned around them.</summary>
    Reported,

    /// <summary>Scouts got away, but none of them had seen a door.</summary>
    SawNothing,

    /// <summary>No scout got away: nothing learned.</summary>
    NoneEscaped,
}

/// <summary>The letter at the end of a probe (template text; no model).</summary>
public static class ScoutText
{
    public static ScoutOutcome Outcome(int escaped, int doorsReported) =>
        escaped == 0 ? ScoutOutcome.NoneEscaped : doorsReported == 0 ? ScoutOutcome.SawNothing : ScoutOutcome.Reported;

    /// <param name="choir">The Hollow Choir's probing swarm, else the Empire's probing raid.</param>
    /// <param name="escaped">Scouts who got off the map alive.</param>
    /// <param name="doorsReported">Doors in the new report.</param>
    /// <param name="lastReportDay">The day of the report the power already had, or -1.</param>
    public static (string Label, string Text) Letter(bool choir, int escaped, int doorsReported, int lastReportDay)
    {
        var who = choir ? "the Hollow Choir" : "the Empire";
        var probe = choir ? "probing swarm" : "probing raid";
        var scouts = choir ? "mechanitors and mechs" : "scouts";
        var older = lastReportDay >= 0
            ? $" Its sieges still have the report from day {lastReportDay} to go on."
            : " Its sieges will have to guess where the way in is.";
        return Outcome(escaped, doorsReported) switch
        {
            ScoutOutcome.Reported => (choir ? "The Choir has your doors" : "Scouts got away",
                $"{Escapers(escaped, choir)} from {who}'s {probe} got away, having seen "
                + $"{(doorsReported == 1 ? "one of your doors" : $"{doorsReported} of your doors")} up close.\n\n"
                + "Its next siege will be planned around them: the camp will face the way in. Moving or walling off those "
                + "doors spoils the report."),
            ScoutOutcome.SawNothing => ("Scouts saw nothing",
                $"{Capital(who)}'s {probe} got away, but none of its {scouts} came close enough to see a way in.{older}"),
            _ => ("No scouts got away",
                $"None of {who}'s {probe} got away. What its {scouts} saw of your defences went no further.{older}"),
        };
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
