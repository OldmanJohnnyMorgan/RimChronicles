using RimChronicles.Core.Persistence;

namespace RimChronicles.Core.Video;

/// <summary>One of the colony's last losses, as it happened (video plan §2.3): kept so a fall can be told by who or what
/// took the last colonists. Saved.</summary>
public sealed class FateRecord : IArchivable
{
    public string Pawn = "";
    public int Tick;
    public Fate Fate;
    public Culprit By;
    public string Faction = "";
    public bool ByNemesis;
    public string Nemesis = "";
    public RimCause Cause;

    /// <summary>Made in Dev Mode (R4).</summary>
    public bool Dev;

    public LastFate ToLastFate() => new(Pawn, Fate, By, Faction.Length > 0 ? Faction : null, ByNemesis, Nemesis.Length > 0 ? Nemesis : null, Cause);

    public void Expose(IArchive archive)
    {
        archive.Value(ref Pawn, "pawn", "");
        archive.Value(ref Tick, "tick");
        archive.Value(ref Fate, "fate");
        archive.Value(ref By, "by");
        archive.Value(ref Faction, "faction", "");
        archive.Value(ref ByNemesis, "byNemesis");
        archive.Value(ref Nemesis, "nemesis", "");
        archive.Value(ref Cause, "cause");
        archive.Value(ref Dev, "dev");
        Pawn ??= "";
        Faction ??= "";
        Nemesis ??= "";
    }
}

/// <summary>
/// The colony's recent losses (V2): every free colonist killed, taken, converted or gone, newest last, one record per
/// pawn (a later fate replaces an earlier one). At a fall, <see cref="Last"/> gives the fates of the colony's last
/// days for <see cref="ColonyFall.Classify"/>. Saved.
/// </summary>
public sealed class FateLedger : IArchivable
{
    /// <summary>A fall looks back this far from the latest loss: 3 days.</summary>
    public const int WindowTicks = 3 * 60000;

    public const int MaxKept = 40;

    public List<FateRecord> Records = [];

    public void Add(FateRecord record)
    {
        Records.RemoveAll(r => r.Pawn == record.Pawn);
        Records.Add(record);
        if (Records.Count > MaxKept)
        {
            Records.RemoveRange(0, Records.Count - MaxKept);
        }
    }

    /// <summary>A pawn came back (rescued, rejoined): no longer lost.</summary>
    public void Forget(string pawn) => Records.RemoveAll(r => r.Pawn == pawn);

    /// <summary>The losses of the colony's last days, oldest first: every record within <see cref="WindowTicks"/> of
    /// the latest, for pawns <paramref name="stillLost"/> says are still gone.</summary>
    public IReadOnlyList<FateRecord> Last(Func<string, bool> stillLost)
    {
        var lost = Records.Where(r => stillLost(r.Pawn)).ToList();
        if (lost.Count == 0)
        {
            return [];
        }

        var from = lost.Max(r => r.Tick) - WindowTicks;
        return lost.Where(r => r.Tick >= from).OrderBy(r => r.Tick).ToList();
    }

    public void Expose(IArchive archive) => archive.DeepList(ref Records, "records");
}

/// <summary>How a book of the colony's story ended (video plan §2, the in-save half of <c>sealed.json</c>): the card
/// and its slots. Ids follow the schemas: <c>pawn-*</c>, <c>faction-*</c>, power ids. Saved.</summary>
public sealed class GameEnd : IArchivable
{
    public string Card = "";
    public int Book = 1;
    public int Tick;
    public int Day;

    /// <summary>Reached through a Dev Mode action or with god mode on (R4): the card shows "(dev)".</summary>
    public bool Dev;

    /// <summary>The mod's ending string, for a victory.</summary>
    public string ModEnding = "";

    public string Rival = "";
    public string Survivor = "";
    public List<string> PowersStanding = [];
    public string Pawn = "";

    /// <summary>"scavenged" or "destroyed", for the Cerebrex.</summary>
    public string Cerebrex = "";

    public List<string> LastPawns = [];
    public string Faction = "";
    public string Nemesis = "";
    public bool Converted;

    /// <summary>The <see cref="RimCause"/> in lower case, for a fall to the rim.</summary>
    public string Cause = "";

    public List<FateRecord> Fates = [];

    /// <summary>What the ending means, in a sentence or two (the epilogue's or eulogy's "how it ended").</summary>
    public string Meaning = "";

    /// <summary>The free colonists alive at the end, and every colonist who died in this book, in order.</summary>
    public List<string> Roster = [];
    public List<string> Memorial = [];

    /// <summary>The epilogue (a victory's) or eulogy (a fall's) as written, without notes; empty until it's written.</summary>
    public string EpilogueText = "";

    /// <summary>"model" or "template".</summary>
    public string EpilogueSource = "";

    /// <summary>The prompt id and version ("eulogy/v1"); empty for the template.</summary>
    public string EpiloguePrompt = "";

    /// <summary>Keeps the epilogue or eulogy once it's written.</summary>
    public void KeepEpilogue(string text, string source, string prompt)
    {
        EpilogueText = text ?? "";
        EpilogueSource = source ?? "";
        EpiloguePrompt = prompt ?? "";
    }

    public VideoEnding Ending => VideoEndings.Get(Card);

    public string CardTitle => VideoEndings.TryGet(Card, out var e) ? e!.CardTitle(Dev) : Card;

    /// <summary>One line for the log and Dev Mode.</summary>
    public string Describe()
    {
        var parts = new List<string> { $"{Card}{(Dev ? " (dev)" : "")}", $"book {Book}", $"day {Day}" };
        void Add(string label, string value)
        {
            if (value.Length > 0)
            {
                parts.Add($"{label} {value}");
            }
        }

        Add("rival", Rival);
        Add("survivor", Survivor);
        Add("standing", string.Join("+", PowersStanding));
        Add("pawn", Pawn);
        Add("cerebrex", Cerebrex);
        Add("faction", Faction);
        Add("nemesis", Nemesis);
        Add("cause", Cause);
        Add("last", string.Join(", ", Fates.Select(f => $"{f.Pawn} {f.Fate.ToString().ToLowerInvariant()}")));
        if (Converted)
        {
            parts.Add("converted");
        }

        return string.Join("; ", parts);
    }

    /// <summary>The record for a fall: the card and slots from <see cref="ColonyFall.Classify"/>.</summary>
    public static GameEnd ForFall(IReadOnlyList<FateRecord> fates, string? finalOperationPower, string? finalOperationFaction)
    {
        var result = ColonyFall.Classify(fates.Select(f => f.ToLastFate()).ToList(), finalOperationPower, finalOperationFaction);
        return new GameEnd
        {
            Card = result.Card.Id,
            Faction = result.Faction ?? "",
            Nemesis = result.Nemesis ?? "",
            Converted = result.Converted,
            Cause = result.Cause == FallCause.Rim ? result.RimCause.ToString().ToLowerInvariant() : "",
            LastPawns = fates.Select(f => f.Pawn).ToList(),
            Fates = fates.ToList(),
        };
    }

    public void Expose(IArchive archive)
    {
        archive.Value(ref Card, "card", "");
        archive.Value(ref Book, "book", 1);
        archive.Value(ref Tick, "tick");
        archive.Value(ref Day, "day");
        archive.Value(ref Dev, "dev");
        archive.Value(ref ModEnding, "modEnding", "");
        archive.Value(ref Rival, "rival", "");
        archive.Value(ref Survivor, "survivor", "");
        archive.Strings(ref PowersStanding, "powersStanding");
        archive.Value(ref Pawn, "pawn", "");
        archive.Value(ref Cerebrex, "cerebrex", "");
        archive.Strings(ref LastPawns, "lastPawns");
        archive.Value(ref Faction, "faction", "");
        archive.Value(ref Nemesis, "nemesis", "");
        archive.Value(ref Converted, "converted");
        archive.Value(ref Cause, "cause", "");
        archive.DeepList(ref Fates, "fates");
        archive.Value(ref Meaning, "meaning", "");
        archive.Strings(ref Roster, "roster");
        archive.Strings(ref Memorial, "memorial");
        Meaning ??= "";
        archive.Value(ref EpilogueText, "epilogueText", "");
        archive.Value(ref EpilogueSource, "epilogueSource", "");
        archive.Value(ref EpiloguePrompt, "epiloguePrompt", "");
        EpilogueText ??= "";
        EpilogueSource ??= "";
        EpiloguePrompt ??= "";
        Card ??= "";
        ModEnding ??= "";
        Rival ??= "";
        Survivor ??= "";
        Pawn ??= "";
        Cerebrex ??= "";
        Faction ??= "";
        Nemesis ??= "";
        Cause ??= "";
    }
}

/// <summary>
/// The colony's endings, book by book (V2): the first ending of a book seals it (R3: at the credits, or at the fall).
/// Later endings in the same book are afterword and aren't recorded. After a fall, new wanderers start the next book.
/// Saved.
/// </summary>
public sealed class EndingBook : IArchivable
{
    public int Book = 1;
    public List<GameEnd> Ends = [];
    public FateLedger Fates = new();

    /// <summary>Every colonist who died in the current book, in order (for the memorial roll).</summary>
    public List<string> Memorial = [];

    public void Died(string pawn)
    {
        if (!Memorial.Contains(pawn))
        {
            Memorial.Add(pawn);
        }
    }

    /// <summary>The ending that sealed the current book, or null while it's open.</summary>
    public GameEnd? Sealed => Ends.LastOrDefault(e => e.Book == Book);

    /// <summary>The current book ended in a fall: new wanderers would start the next one.</summary>
    public bool Fell => Sealed is { } e && VideoEndings.TryGet(e.Card, out var card) && card!.Group == EndingGroup.Fall;

    /// <summary>Seals the current book with <paramref name="end"/>, unless it's already sealed. True if it was recorded.</summary>
    public bool Record(GameEnd end)
    {
        if (Sealed is not null || !VideoEndings.TryGet(end.Card, out var card) || card!.Group == EndingGroup.Open)
        {
            return false;
        }

        end.Book = Book;
        end.Memorial = Memorial.ToList();
        Ends.Add(end);
        return true;
    }

    /// <summary>New wanderers took up the fallen colony: the next book opens and the old losses are forgotten.</summary>
    public bool NewBook()
    {
        if (!Fell)
        {
            return false;
        }

        Book++;
        Fates.Records.Clear();
        Memorial.Clear();
        return true;
    }

    public void Expose(IArchive archive)
    {
        archive.Value(ref Book, "book", 1);
        archive.DeepList(ref Ends, "ends");
        archive.Deep(ref Fates, "fates");
        archive.Strings(ref Memorial, "memorial");
        if (Book < 1)
        {
            Book = 1;
        }
    }
}
