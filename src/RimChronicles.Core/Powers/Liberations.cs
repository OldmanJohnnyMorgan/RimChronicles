using RimChronicles.Core.Persistence;
using RimChronicles.Core.Plots;

namespace RimChronicles.Core.Powers;

/// <summary>Where a liberation stands.</summary>
public static class LiberationState
{
    /// <summary>Waiting for a free slot (at most <see cref="Liberations.MaxOpen"/> quests are open at once).</summary>
    public const string Queued = "Queued";

    /// <summary>Its quest is offered or under way.</summary>
    public const string Offered = "Offered";

    /// <summary>The town was freed.</summary>
    public const string Success = QuestOutcome.Success;

    /// <summary>Accepted, then failed or ran out of time.</summary>
    public const string Fail = QuestOutcome.Fail;

    /// <summary>Offered and never accepted: it counts for nothing.</summary>
    public const string Ignored = QuestOutcome.Ignored;

    /// <summary>Never offered: by its turn the town was lost, freed, out of reach or its owner gone.</summary>
    public const string Lapsed = "Lapsed";
}

/// <summary>One conquered town the colony may free.</summary>
public sealed class LiberationEntry : IArchivable
{
    /// <summary>The day the town fell.</summary>
    public int Day;

    public string Settlement = "";

    /// <summary>The power holding it, by id.</summary>
    public string Holder = "";

    /// <summary>The faction it was taken from, by name: who gets it back.</summary>
    public string Former = "";

    public string State = LiberationState.Queued;

    /// <summary>The game's quest id while offered, else -1.</summary>
    public int QuestId = -1;

    public bool Open => State is LiberationState.Queued or LiberationState.Offered;

    public void Expose(IArchive archive)
    {
        archive.Value(ref Day, "day");
        archive.Value(ref Settlement, "settlement", "");
        archive.Value(ref Holder, "holder", "");
        archive.Value(ref Former, "former", "");
        archive.Value(ref State, "state", LiberationState.Queued);
        archive.Value(ref QuestId, "questId", -1);
        Settlement ??= "";
        Holder ??= "";
        Former ??= "";
        State ??= LiberationState.Queued;
    }
}

/// <summary>Where a liberation's result counts.</summary>
/// <param name="Front">True once the War in Heaven is on: a win moves the front +1, a loss −1.</param>
/// <param name="Plot">Before the war: the power whose plot records it as a job won or lost.</param>
public sealed record LiberationCredit(bool Front, Power? Plot);

/// <summary>
/// Towns the powers conquer, told to the colony the next day and offered back as liberation quests (playtest
/// 2026-11-30). A colony sided with a power is asked to free the towns its ally loses to the rival; an independent colony
/// may free the towns either power takes from the other factions. Each freed town goes back to the faction it was taken
/// from. At most <see cref="MaxOpen"/> quests are open at once; the rest wait their turn. Saved with the game.
/// </summary>
public sealed class Liberations : IArchivable
{
    public const int MaxOpen = 2;

    /// <summary>Only towns within this many world tiles of the colony are offered (as Reclaimed Holdings are).</summary>
    public const float MaxTiles = 30;

    /// <summary>Finished entries kept for the Dev Mode view.</summary>
    public const int MaxFinishedKept = 30;

    /// <summary>The last day whose conquests were told to the colony; -1 until the first daily check, which starts from
    /// yesterday instead of telling the whole history (a save from before this feature).</summary>
    public int NoticedThroughDay = -1;

    public List<LiberationEntry> Entries = [];

    /// <summary>
    /// Whether the colony is asked to free a town <paramref name="holder"/> took from <paramref name="formerFaction"/>.
    /// Sided with a power: only towns that power lost to its rival. Independent: only towns taken from a faction that
    /// isn't a power (<paramref name="powerFactions"/>, by name) and isn't hostile to the colony. Undeclared: never.
    /// </summary>
    public static bool Eligible(string side, Power holder, string formerFaction, IReadOnlyDictionary<Power, string> powerFactions, bool formerHostile)
    {
        if (side == Side.Undeclared || formerFaction.Length == 0)
        {
            return false;
        }

        if (side == Side.Independent)
        {
            return !formerHostile && !powerFactions.Values.Contains(formerFaction);
        }

        return holder.Id != side && Power.All.FirstOrDefault(p => p.Id == side) is { } ally
            && powerFactions.TryGetValue(ally, out var allyName) && allyName == formerFaction;
    }

    /// <summary>Where a result counts: the front once the war is on; before it, a job for the ally's plot, or, for an
    /// independent colony, a job against the holder's plot (which counts against its reckoning). Null when it counts
    /// nowhere (an undeclared colony).</summary>
    public static LiberationCredit? CreditFor(string side, Power holder, bool warStarted)
    {
        if (side == Side.Undeclared)
        {
            return null;
        }

        if (warStarted)
        {
            return new LiberationCredit(true, null);
        }

        return side == Side.Independent ? new LiberationCredit(false, holder) : new LiberationCredit(false, Power.All.FirstOrDefault(p => p.Id == side));
    }

    /// <summary>Queues a town for liberation, unless it's already waiting or offered.</summary>
    public bool Queue(int day, string settlement, Power holder, string former)
    {
        if (Entries.Any(e => e.Open && e.Settlement == settlement))
        {
            return false;
        }

        Entries.Add(new LiberationEntry { Day = day, Settlement = settlement, Holder = holder.Id, Former = former });
        return true;
    }

    public int OpenQuests => Entries.Count(e => e.State == LiberationState.Offered);

    /// <summary>The queued towns to try now, oldest first, while slots are free.</summary>
    public IReadOnlyList<LiberationEntry> Waiting => Entries.Where(e => e.State == LiberationState.Queued).OrderBy(e => e.Day).ToList();

    /// <summary>Drops the oldest finished entries past <see cref="MaxFinishedKept"/>.</summary>
    public void Prune()
    {
        var finished = Entries.Where(e => !e.Open).ToList();
        foreach (var old in finished.Take(Math.Max(0, finished.Count - MaxFinishedKept)))
        {
            Entries.Remove(old);
        }
    }

    public void Expose(IArchive archive)
    {
        archive.Value(ref NoticedThroughDay, "noticedThroughDay", -1);
        archive.DeepList(ref Entries, "entries");
        Entries ??= [];
        Entries.RemoveAll(e => e is null);
    }
}
