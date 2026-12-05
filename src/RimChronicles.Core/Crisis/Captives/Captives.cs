using RimChronicles.Core.Crisis.Units;
using RimChronicles.Core.Persistence;

namespace RimChronicles.Core.Crisis.Captives;

/// <summary>What a captured Imperial knows, by what they were (crisis spec §5.6: "rank sets how high and what they know").</summary>
public enum CaptiveRank
{
    None,
    Soldier,
    Breacher,
    Herald,
    Psyker,
    Officer,
}

/// <summary>What an intel item does (crisis spec §5.6, tech spec §4.7). Applied by <see cref="IntelEffects"/>.</summary>
public enum IntelEffect
{
    /// <summary>Reveals the garrison of one known Imperial site.</summary>
    Garrison,

    /// <summary>Warns of the next operation's type and earliest day, and holds the crisis to it.</summary>
    NextOperation,

    /// <summary>The next orbital strike called fails.</summary>
    UplinkCodes,

    /// <summary>Reveals a psychic relay site, and the next psychic assault comes with fewer adepts.</summary>
    RelayLocation,

    /// <summary>Reveals the Citadel keep's side entrance (used by the Citadel, C12).</summary>
    CitadelPlans,
}

/// <summary>An intel item as plain data (the game reads it from an <c>IntelDef</c>).</summary>
public sealed record IntelSpec(string Id, IReadOnlyList<CaptiveRank> Ranks, IntelEffect Effect, int ExpiryDays = 0, double Weight = 1)
{
    public string Label { get; init; } = Id;

    /// <summary>Whose secret it is (a <see cref="Powers.Power"/> id): only that power's captives can give it up, and it
    /// works on that power's crisis. The Empire's unless said otherwise.</summary>
    public string Power { get; init; } = Powers.Power.Empire.Id;
}

/// <summary>An Imperial held by the colony, for interrogation, defection and the summary. Saved in <see cref="CrisisState"/>.</summary>
public sealed class CaptiveRecord : IArchivable
{
    public string PawnId = "";
    public string Name = "";
    public CaptiveRank Rank;
    public int Day;
    public int Interrogations;

    /// <summary>The intel ids this captive has given, in order.</summary>
    public List<string> Told = [];

    public void Expose(IArchive archive)
    {
        archive.Value(ref PawnId, "pawnId", "");
        archive.Value(ref Name, "name", "");
        archive.Value(ref Rank, "rank", CaptiveRank.None);
        archive.Value(ref Day, "day");
        archive.Value(ref Interrogations, "interrogations");
        archive.Strings(ref Told, "told");
        PawnId ??= "";
        Name ??= "";
        Told ??= [];
    }
}

/// <summary>A captive who joined the colony after interrogation (crisis spec §5.6).</summary>
public sealed class DefectorRecord : IArchivable
{
    public string PawnId = "";
    public string Name = "";
    public CaptiveRank Rank;
    public int Day;

    public void Expose(IArchive archive)
    {
        archive.Value(ref PawnId, "pawnId", "");
        archive.Value(ref Name, "name", "");
        archive.Value(ref Rank, "rank", CaptiveRank.None);
        archive.Value(ref Day, "day");
        PawnId ??= "";
        Name ??= "";
    }
}

/// <summary>One item in the colony's intel log.</summary>
public sealed class IntelRecord : IArchivable
{
    public int Day;
    public string Intel = "";
    public string Text = "";

    /// <summary>-1: never goes stale.</summary>
    public int ExpiresDay = -1;

    public bool Expired(int today) => ExpiresDay >= 0 && today > ExpiresDay;

    public void Expose(IArchive archive)
    {
        archive.Value(ref Day, "day");
        archive.Value(ref Intel, "intel", "");
        archive.Value(ref Text, "text", "");
        archive.Value(ref ExpiresDay, "expiresDay", -1);
        Intel ??= "";
        Text ??= "";
    }
}

/// <summary>A warned-of operation: the crisis holds to it until it fires or the warning goes stale.</summary>
public sealed class OperationForecast : IArchivable
{
    public string Operation = "";
    public int EarliestDay;
    public int ExpiresDay;

    public bool Valid(int today) => Operation.Length > 0 && today <= ExpiresDay;

    public void Expose(IArchive archive)
    {
        archive.Value(ref Operation, "operation", "");
        archive.Value(ref EarliestDay, "earliestDay");
        archive.Value(ref ExpiresDay, "expiresDay");
        Operation ??= "";
    }
}

/// <summary>How a session of interrogation went.</summary>
public sealed record SessionResult(bool Success, IntelSpec? Intel, float ResistanceLoss, float WillLoss, string? NothingToTell);

/// <summary>
/// The captive rules (crisis spec §5.6, tech spec §4.7): resistance and will by rank, how much each rank can tell,
/// the interrogation chance, and what a session costs the captive. Numbers are first guesses for the balance pass (C14).
/// </summary>
public static class CaptiveRules
{
    /// <summary>Resistance and will ranges by rank: high, rising with rank (vanilla raiders: about 15–25 and 3–6).
    /// The unit pawn kinds carry these ranges; a test checks they match.</summary>
    public static (float Min, float Max) Resistance(CaptiveRank rank) => rank switch
    {
        CaptiveRank.Soldier => (35, 50),
        CaptiveRank.Breacher => (30, 45),
        CaptiveRank.Herald => (45, 60),
        CaptiveRank.Psyker => (60, 80),
        CaptiveRank.Officer => (90, 120),
        _ => (0, 0),
    };

    public static (float Min, float Max) Will(CaptiveRank rank) => rank switch
    {
        CaptiveRank.Soldier => (7, 9),
        CaptiveRank.Breacher => (6, 8),
        CaptiveRank.Herald => (8, 10),
        CaptiveRank.Psyker => (11, 14),
        CaptiveRank.Officer => (18, 22),
        _ => (0, 0),
    };

    /// <summary>How many intel items a captive of this rank can give.</summary>
    public static int MaxIntel(CaptiveRank rank) => rank switch
    {
        CaptiveRank.Soldier or CaptiveRank.Breacher => 1,
        CaptiveRank.Herald or CaptiveRank.Psyker => 2,
        CaptiveRank.Officer => 3,
        _ => 0,
    };

    public static CaptiveRank RankOf(UnitRole role) => role switch
    {
        UnitRole.Praetorian => CaptiveRank.Soldier,
        UnitRole.Breacher => CaptiveRank.Breacher,
        UnitRole.Herald => CaptiveRank.Herald,
        UnitRole.Adept => CaptiveRank.Psyker,
        UnitRole.Stellarch => CaptiveRank.Officer,

        // The Choir's mechanitors (playtest 2026-12-05), each as the Imperial rank whose secrets theirs mirror: a
        // chorister knows what a soldier does, a cantor calls drops as a herald calls strikes, a choirmaster knows the
        // resonators as an adept knows the relays, and the First Voice knows the Cathedral.
        UnitRole.Chorister => CaptiveRank.Soldier,
        UnitRole.Cantor => CaptiveRank.Herald,
        UnitRole.Choirmaster => CaptiveRank.Psyker,
        UnitRole.FirstVoice => CaptiveRank.Officer,
        _ => CaptiveRank.None,
    };

    /// <summary>The power whose captive a unit of this role is, or null for those who know nothing.</summary>
    public static string? PowerOf(UnitRole role) => role switch
    {
        UnitRole.Chorister or UnitRole.Cantor or UnitRole.Choirmaster or UnitRole.FirstVoice => Powers.Power.Choir.Id,
        _ when RankOf(role) != CaptiveRank.None => Powers.Power.Empire.Id,
        _ => null,
    };

    /// <summary>The chance one session gets intel, from the warden's social impact (vanilla's identity interrogation:
    /// 15% per point of social impact), harder for higher ranks.</summary>
    public static float Chance(float socialImpact, CaptiveRank rank)
    {
        var penalty = rank switch
        {
            CaptiveRank.Herald => 0.8f,
            CaptiveRank.Psyker => 0.7f,
            CaptiveRank.Officer => 0.5f,
            _ => 1f,
        };
        return Math.Clamp(socialImpact * 0.35f * penalty, 0.05f, 0.8f);
    }

    /// <summary>A warden questions a captive only above this share of their health: the fists stop before they'd
    /// risk the captive's life (playtest 2026-12-05).</summary>
    public const float QuestionMinHealth = 0.6f;

    /// <summary>Blunt damage per blow: bruises, never enough to break a bone on its own.</summary>
    public const float BlowMin = 2;

    public const float BlowMax = 4;

    /// <summary>How many blows one session's questioning lands: 1 to 3.</summary>
    public static int Blows(double roll) => 1 + (int)(Math.Clamp(roll, 0, 0.999999) * 3);

    /// <summary>How much faster than a recruiter's or enslaver's talk (vanilla: 1 × negotiation ability a visit) an
    /// interrogation wears resistance and will down: the fists (playtest 2026-12-05).</summary>
    public const float BreakFactor = 3;

    /// <summary>Why a captive can't be interrogated, or null if they can.</summary>
    public static string? NothingToTell(CaptiveRank rank, CaptiveRecord? record) =>
        rank == CaptiveRank.None ? "knows nothing worth telling"
        : record is not null && record.Told.Count >= MaxIntel(rank) ? "has told all they know"
        : null;

    /// <summary>A captive talks only once broken: no resistance and no will left.</summary>
    public static bool Broken(float resistance, float will) => resistance <= 0 && will <= 0;

    /// <summary>
    /// One interrogation session (playtest 2026-12-05: "they should have to break both before intel"). While the captive
    /// has resistance, it wears that down, <see cref="BreakFactor"/> × the warden's negotiation ability; then their will,
    /// the same way. Only a broken captive can talk: with <paramref name="roll"/> under the chance, they give an item they
    /// haven't given yet from <paramref name="intel"/> (the caller passes only what would be of use now), weighted by
    /// <paramref name="pick"/>.
    /// </summary>
    public static SessionResult Session(CaptiveRank rank, CaptiveRecord record, IReadOnlyList<IntelSpec> intel, float socialImpact, double roll, double pick,
        float resistance = 0, float will = 0, float negotiation = 1)
    {
        if (NothingToTell(rank, record) is { } why)
        {
            return new SessionResult(false, null, 0, 0, why);
        }

        record.Interrogations++;
        var wear = BreakFactor * Math.Max(0.1f, negotiation);
        if (resistance > 0)
        {
            return new SessionResult(false, null, Math.Min(resistance, wear), 0, null);
        }

        if (will > 0)
        {
            return new SessionResult(false, null, 0, Math.Min(will, wear), null);
        }

        if (roll >= Chance(socialImpact, rank))
        {
            return new SessionResult(false, null, 0, 0, null);
        }

        var fresh = intel.Where(i => i.Ranks.Contains(rank) && i.Weight > 0 && !record.Told.Contains(i.Id)).ToList();
        var item = WeightedPick(fresh, pick);
        if (item is not null)
        {
            record.Told.Add(item.Id);
        }

        return new SessionResult(item is not null, item, 0, 0, null);
    }

    public static IntelSpec? WeightedPick(IReadOnlyList<IntelSpec> items, double roll)
    {
        var total = items.Sum(i => i.Weight);
        if (total <= 0)
        {
            return null;
        }

        var at = Math.Clamp(roll, 0, 0.999999) * total;
        foreach (var item in items)
        {
            if ((at -= item.Weight) < 0)
            {
                return item;
            }
        }

        return items[^1];
    }

    /// <summary>A captive let go: a cheaper next operation (crisis spec §5.6: "a small goodwill or a one-time reduced
    /// operation"; the game adds the goodwill).</summary>
    public const float ReleaseBudgetFactor = 0.85f;

    public const int ReleaseGoodwill = 5;
}

/// <summary>What applying an intel item did, and what the game still has to do for it.</summary>
public sealed record IntelOutcome(string Text)
{
    /// <summary>An archetype name ("PsychicRelay") whose site the game should put on the world map.</summary>
    public string? RevealSite { get; init; }

    /// <summary>The game should report the garrison of a known Imperial site.</summary>
    public bool RevealGarrison { get; init; }
}

/// <summary>
/// The intel effects on <see cref="CrisisState"/> (tech spec §4.7): Core decides what changes and what to tell; the game
/// adds the parts that need the world (revealing a site, counting a garrison). Every item is logged.
/// </summary>
public static class IntelEffects
{
    /// <summary>A warning holds for this many days after the earliest day.</summary>
    public const int ForecastSlackDays = 5;

    public const int MaxStrikeJams = 2;

    public static IntelOutcome Apply(IntelSpec intel, CrisisState state, CrisisContext context, int today, double roll)
    {
        var choir = intel.Power == Powers.Power.Choir.Id;
        var outcome = intel.Effect switch
        {
            IntelEffect.NextOperation => Forecast(state, context, today, roll, choir),
            IntelEffect.UplinkCodes => Jam(state, choir),
            IntelEffect.RelayLocation => Relay(state, choir),
            IntelEffect.CitadelPlans => Plans(state, choir),
            _ => new IntelOutcome($"They gave up the size of {(choir ? "a Choir" : "an Imperial")} garrison.") { RevealGarrison = true },
        };
        state.Intel.Add(new IntelRecord
        {
            Day = today, Intel = intel.Id, Text = outcome.Text, ExpiresDay = intel.ExpiryDays > 0 ? today + intel.ExpiryDays : -1,
        });
        if (state.Intel.Count > CrisisState.MaxIntel)
        {
            state.Intel.RemoveRange(0, state.Intel.Count - CrisisState.MaxIntel);
        }

        return outcome;
    }

    /// <summary>
    /// Whether an item would do anything now (playtest 2026-12-05: intel "wasn't useful"): a forecast only when none is
    /// standing and some operation could come; codes only below the cap; a relay or resonator only when the next
    /// assault or Hum isn't already short; plans only once. A garrison needs a known site, which the game checks.
    /// </summary>
    public static bool Useful(IntelSpec intel, CrisisState state, CrisisContext context, int today) => intel.Effect switch
    {
        IntelEffect.NextOperation => !state.Forecast.Valid(today) && CanForecast(state, context, today),
        IntelEffect.UplinkCodes => state.StrikeJams < MaxStrikeJams,
        IntelEffect.RelayLocation => !state.AdeptShortfall,
        IntelEffect.CitadelPlans => !state.KeepEntranceKnown,
        _ => true,
    };

    private static bool CanForecast(CrisisState state, CrisisContext context, int today)
    {
        var gap = Math.Clamp(context.GapDays, CrisisArc.MinGapDays, CrisisArc.MaxGapDays);
        var earliest = Math.Max(today + 1, state.LastOperationDay < 0 ? today + 1 : state.LastOperationDay + gap);
        return CrisisArc.Allowed(context with { State = state }, earliest, ignoreBuilt: false, out _).Any(o => !o.FinaleOnly);
    }

    /// <summary>Picks the next operation now, by weight among those allowed on the earliest day it could come, and
    /// holds the crisis to it (<see cref="CrisisArc.Allowed"/> honours the forecast).</summary>
    private static IntelOutcome Forecast(CrisisState state, CrisisContext context, int today, double roll, bool choir)
    {
        var gap = Math.Clamp(context.GapDays, CrisisArc.MinGapDays, CrisisArc.MaxGapDays);
        var earliest = Math.Max(today + 1, state.LastOperationDay < 0 ? today + 1 : state.LastOperationDay + gap);
        state.Forecast = new OperationForecast();
        var options = CrisisArc.Allowed(context with { State = state }, earliest, ignoreBuilt: false, out _)
            .Where(o => !o.FinaleOnly).ToList();
        if (Pick(options, roll) is not { } op)
        {
            return new IntelOutcome("They knew of no operation being readied.");
        }

        state.Forecast = new OperationForecast { Operation = op.Step, EarliestDay = earliest, ExpiresDay = earliest + ForecastSlackDays };
        return new IntelOutcome($"The {(choir ? "Choir's next" : "next Imperial")} operation is {Describe(op.Step)}, no sooner than day {earliest}.");
    }

    private static OperationSpec? Pick(IReadOnlyList<OperationSpec> options, double roll)
    {
        var total = options.Sum(o => o.Weight);
        if (total <= 0)
        {
            return null;
        }

        var at = Math.Clamp(roll, 0, 0.999999) * total;
        foreach (var o in options)
        {
            if ((at -= o.Weight) < 0)
            {
                return o;
            }
        }

        return options[^1];
    }

    private static IntelOutcome Jam(CrisisState state, bool choir)
    {
        state.StrikeJams = Math.Min(MaxStrikeJams, state.StrikeJams + 1);
        return new IntelOutcome(choir
            ? "They gave up the Choir's signal codes: the next cluster drop the Choir calls will fail."
            : "They gave up the uplink codes: the next orbital strike the Empire calls will fail.");
    }

    /// <summary>The Empire's next psychic assault comes short of adepts; the Choir's next Hum, a resonator short.</summary>
    private static IntelOutcome Relay(CrisisState state, bool choir)
    {
        state.AdeptShortfall = true;
        return choir
            ? new IntelOutcome("They gave up where a Choir resonator stands, and that the next Hum will come a resonator short.") { RevealSite = "Resonator" }
            : new IntelOutcome("They gave up where a psychic relay stands, and that the next psychic assault is short of adepts.") { RevealSite = "PsychicRelay" };
    }

    private static IntelOutcome Plans(CrisisState state, bool choir)
    {
        state.KeepEntranceKnown = true;
        return new IntelOutcome(choir
            ? "They gave up the Cathedral's plans: there's a side entrance into its heart."
            : "They gave up the Citadel's plans: there's a side entrance into the keep.");
    }

    public static string Describe(string step) => step switch
    {
        CrisisOperations.ProbingRaid => "a probing raid",
        CrisisOperations.Breach => "a breach",
        CrisisOperations.PsychicAssault => "a psychic assault",
        CrisisOperations.Retrieval => "a retrieval strike for its captives",
        CrisisOperations.SiegeWithBombardment => "a siege",
        CrisisOperations.Decapitation => "a drop-pod strike on the colony's leader",
        CrisisOperations.FinalAssault => "the final assault",
        CrisisOperations.ProbingSwarm => "a probing swarm",
        CrisisOperations.TunnelBreach => "a tunnel breach",
        CrisisOperations.TheHum => "the Hum, with resonators dropped near the colony",
        CrisisOperations.ClusterSiege => "a cluster siege",
        CrisisOperations.Burrowing => "mechs burrowing up beside the colony's leader",
        CrisisOperations.FinalChorus => "the final chorus",
        _ => step,
    };
}
