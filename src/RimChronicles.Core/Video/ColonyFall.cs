namespace RimChronicles.Core.Video;

/// <summary>Who or what brought the colony down (video plan §2.3): picks the fall's ending card.</summary>
public enum FallCause
{
    /// <summary>The Empire's forces: the Final Assault, or any Imperial attack that took the last colonists.</summary>
    Empire,

    /// <summary>The Hollow Choir: its mechs, the Final Chorus, or the last colonist converted.</summary>
    Choir,

    /// <summary>The colony's nemesis killed or took the last colonist.</summary>
    Nemesis,

    /// <summary>Any other faction's raid.</summary>
    Raid,

    /// <summary>No one died at the end: the last colonists were taken prisoner (by anyone but the powers).</summary>
    Captured,

    /// <summary>Hunger, cold, heat, disease, animals, mental breaks, accidents, or unknown.</summary>
    Rim,
}

/// <summary>What became of one of the last free colonists.</summary>
public enum Fate
{
    /// <summary>Killed by someone (<see cref="LastFate.By"/>).</summary>
    Killed,

    /// <summary>Died of no one's hand: hunger, cold, disease, an accident.</summary>
    Died,

    Captured,
    Kidnapped,

    /// <summary>Converted by the Choir.</summary>
    Converted,

    /// <summary>Walked away: a mental break, a quest, leaving the faction.</summary>
    Left,
}

/// <summary>Who did it, as far as the story is concerned.</summary>
public enum Culprit
{
    None,
    Empire,
    Choir,

    /// <summary>Any other faction (raiders, tribes, mechanoids, insects).</summary>
    Faction,

    /// <summary>Wild or manhunting animals.</summary>
    Animal,
}

/// <summary>The death's cause, for <see cref="FallCause.Rim"/>; in <c>sealed.json</c> as lower case.</summary>
public enum RimCause
{
    Unknown,
    Hunger,
    Cold,
    Heat,
    Disease,
    Animals,
    Mental,
    Accident,
}

/// <summary>One of the last colonists' fates, as the game saw it. <paramref name="Faction"/> is the culprit's faction
/// id (<c>faction-*</c>), if any; <paramref name="ByNemesis"/>: the colony's nemesis did it in person.</summary>
public sealed record LastFate(string Pawn, Fate Fate, Culprit By = Culprit.None, string? Faction = null, bool ByNemesis = false,
    string? Nemesis = null, RimCause Cause = RimCause.Unknown);

/// <summary>How the colony fell: the cause (the card), the faction behind it, the nemesis, whether the Choir converted
/// anyone, and the plain cause for a fall to the rim.</summary>
public sealed record FallResult(FallCause Cause, string? Faction, string? Nemesis, bool Converted, RimCause RimCause)
{
    public VideoEnding Card => VideoEndings.ForFall(Cause);
}

/// <summary>
/// Sorts a fall's cause from the last colonists' fates (video plan §2.3, V1). The game passes the free colonists lost
/// in the colony's last days, oldest first (always including the one whose loss ended it), and the power whose final
/// operation (the Final Assault or Final Chorus) was on the colony then, if any. In order:
/// <list type="number">
/// <item>A power's final operation was on: that power.</item>
/// <item>Anyone converted: the Choir.</item>
/// <item>A power killed or took any of them: the power that took the most (on a tie, the one that took the latest).</item>
/// <item>The nemesis killed or took any of them: the nemesis.</item>
/// <item>No one died and all were taken: captured.</item>
/// <item>A faction killed any of them: a raid, by the faction that killed the most (on a tie, the latest).</item>
/// <item>Otherwise the rim, with the latest death's cause (animals for a killing by animals, mental for walking off).</item>
/// </list>
/// </summary>
public static class ColonyFall
{
    public static FallResult Classify(IReadOnlyList<LastFate> fates, string? finalOperationPower = null, string? finalOperationFaction = null)
    {
        var converted = fates.Any(f => f.Fate == Fate.Converted);
        var nemesis = fates.LastOrDefault(f => f.ByNemesis);

        if (finalOperationPower == Powers.Power.Empire.Id)
        {
            return new(FallCause.Empire, finalOperationFaction ?? FactionOf(fates, Culprit.Empire), null, converted, RimCause.Unknown);
        }

        if (finalOperationPower == Powers.Power.Choir.Id || converted)
        {
            return new(FallCause.Choir, finalOperationFaction ?? FactionOf(fates, Culprit.Choir), null, converted, RimCause.Unknown);
        }

        var power = Most(fates.Where(f => f.By is Culprit.Empire or Culprit.Choir && Taken(f)).ToList(), f => f.By);
        if (power is { } p)
        {
            var cause = p.By == Culprit.Empire ? FallCause.Empire : FallCause.Choir;
            return new(cause, FactionOf(fates, p.By), null, converted, RimCause.Unknown);
        }

        if (nemesis is not null)
        {
            return new(FallCause.Nemesis, nemesis.Faction, nemesis.Nemesis, converted, RimCause.Unknown);
        }

        if (fates.Count > 0 && fates.All(f => f.Fate is Fate.Captured or Fate.Kidnapped))
        {
            return new(FallCause.Captured, fates[^1].Faction, null, converted, RimCause.Unknown);
        }

        var raid = Most(fates.Where(f => f.By == Culprit.Faction && Taken(f) && f.Faction is not null).ToList(), f => f.Faction);
        if (raid is not null)
        {
            return new(FallCause.Raid, raid.Faction, null, converted, RimCause.Unknown);
        }

        return new(FallCause.Rim, null, null, converted, RimCauseOf(fates));
    }

    private static bool Taken(LastFate f) => f.Fate is Fate.Killed or Fate.Captured or Fate.Kidnapped;

    /// <summary>The latest fate of the group that took the most; on a tie, the group whose latest fate came last.</summary>
    private static LastFate? Most<TKey>(IReadOnlyList<LastFate> fates, Func<LastFate, TKey> key) =>
        fates.Select((f, i) => (f, i))
            .GroupBy(x => key(x.f))
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Max(x => x.i))
            .Select(g => g.Last().f)
            .FirstOrDefault();

    private static string? FactionOf(IReadOnlyList<LastFate> fates, Culprit by) => fates.LastOrDefault(f => f.By == by && f.Faction is not null)?.Faction;

    private static RimCause RimCauseOf(IReadOnlyList<LastFate> fates)
    {
        var last = fates.LastOrDefault(f => f.Fate is Fate.Died or Fate.Killed) ?? fates.LastOrDefault();
        return last switch
        {
            null => RimCause.Unknown,
            { By: Culprit.Animal } => RimCause.Animals,
            { Fate: Fate.Left } when last.Cause == RimCause.Unknown => RimCause.Mental,
            _ => last.Cause,
        };
    }
}
