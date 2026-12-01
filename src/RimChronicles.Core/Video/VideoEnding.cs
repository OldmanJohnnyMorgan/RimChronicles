using RimChronicles.Core.Choir;
using RimChronicles.Core.Empire;
using RimChronicles.Core.War;

namespace RimChronicles.Core.Video;

/// <summary>The kinds of ending card (video plan §2).</summary>
public enum EndingGroup
{
    /// <summary>The mod's own endings.</summary>
    Victory,

    /// <summary>RimWorld's own endings; the mod's story may still be running.</summary>
    Vanilla,

    /// <summary>The colony falls: no free colonist is left.</summary>
    Fall,

    /// <summary>Not an ending: an export from a game that hasn't ended.</summary>
    Open,
}

/// <summary>RimWorld's own endings, each from the 1.7 code that shows its credits.</summary>
public enum VanillaEnding
{
    /// <summary><c>ShipCountdown</c>.</summary>
    ShipLaunch,

    /// <summary><c>QuestPart_EndGame</c> (Royalty).</summary>
    RoyalAscent,

    /// <summary><c>ArchonexusCountdown</c> (Ideology).</summary>
    Archonexus,

    /// <summary><c>VoidAwakeningUtility</c>, embrace the void (Anomaly).</summary>
    VoidEmbraced,

    /// <summary><c>VoidAwakeningUtility</c>, disrupt the link (Anomaly).</summary>
    VoidDisrupted,

    /// <summary><c>CompCerebrexCore</c>, scavenged or destroyed (Odyssey).</summary>
    Cerebrex,
}

/// <summary>One ending card: its id (the one the video package and templates use), group, title and the extra fields
/// <c>sealed.json</c> carries for it. The list must match <c>docs/SPEC-video-feature/schemas/endings.json</c>.</summary>
public sealed record VideoEnding(string Id, EndingGroup Group, string Title, IReadOnlyList<string> Slots, string? Needs = null)
{
    /// <summary>The title as the card shows it: "(dev)" after it when Dev Mode reached the ending (R4).</summary>
    public string CardTitle(bool dev) => dev ? $"{Title} (dev)" : Title;
}

/// <summary>
/// Every ending card (video plan §2, V1): the mod's victories, vanilla's endings, the colony's falls and the story so
/// far, and which card an ending gets. Plain lookups; the game says what happened.
/// </summary>
public static class VideoEndings
{
    public const string Imperial = "imperial";
    public const string ImperialWar = "imperial-war";
    public const string Choral = "choral";
    public const string ChoralWar = "choral-war";
    public const string Independence = "independence";
    public const string IndependenceWar = "independence-war";
    public const string IndependenceTotal = "independence-total";
    public const string Resistance = "resistance";
    public const string Silenced = "silenced";
    public const string ShipLaunch = "ship-launch";
    public const string RoyalAscent = "royal-ascent";
    public const string Archonexus = "archonexus";
    public const string VoidEmbraced = "void-embraced";
    public const string VoidDisrupted = "void-disrupted";
    public const string Cerebrex = "cerebrex";
    public const string FallenEmpire = "fallen-empire";
    public const string FallenChoir = "fallen-choir";
    public const string FallenNemesis = "fallen-nemesis";
    public const string FallenRaid = "fallen-raid";
    public const string FallenCaptured = "fallen-captured";
    public const string FallenRim = "fallen-rim";
    public const string StorySoFar = "story-so-far";

    private static readonly string[] Standing = ["powers_standing"];

    /// <summary>Every card, in the order of the plan and <c>endings.json</c>.</summary>
    public static readonly IReadOnlyList<VideoEnding> All =
    [
        new(Imperial, EndingGroup.Victory, "Imperial Victory", []),
        new(ImperialWar, EndingGroup.Victory, "Imperial Victory", ["rival"]),
        new(Choral, EndingGroup.Victory, "Choral Victory", []),
        new(ChoralWar, EndingGroup.Victory, "Choral Victory", ["rival"]),
        new(Independence, EndingGroup.Victory, "Independence", []),
        new(IndependenceWar, EndingGroup.Victory, "Independence", ["survivor", "rival"]),
        new(IndependenceTotal, EndingGroup.Victory, "Total Independence", []),
        new(Resistance, EndingGroup.Victory, "Resistance Victory", []),
        new(Silenced, EndingGroup.Victory, "The Choir Silenced", []),

        new(ShipLaunch, EndingGroup.Vanilla, "They Left the Rim", Standing),
        new(RoyalAscent, EndingGroup.Vanilla, "The Royal Ascent", Standing, "Royalty"),
        new(Archonexus, EndingGroup.Vanilla, "The Archonexus", Standing, "Ideology"),
        new(VoidEmbraced, EndingGroup.Vanilla, "Embraced the Void", ["pawn", "powers_standing"], "Anomaly"),
        new(VoidDisrupted, EndingGroup.Vanilla, "The Link Broken", ["pawn", "powers_standing"], "Anomaly"),
        new(Cerebrex, EndingGroup.Vanilla, "The Cerebrex Core", ["pawn", "cerebrex", "powers_standing"], "Odyssey"),

        new(FallenEmpire, EndingGroup.Fall, "Fallen to the Empire", ["last_pawns", "faction"]),
        new(FallenChoir, EndingGroup.Fall, "Taken by the Choir", ["last_pawns", "faction", "converted"]),
        new(FallenNemesis, EndingGroup.Fall, "The Nemesis Won", ["last_pawns", "nemesis", "faction"]),
        new(FallenRaid, EndingGroup.Fall, "Overrun", ["last_pawns", "faction"]),
        new(FallenCaptured, EndingGroup.Fall, "Taken", ["last_pawns", "faction"]),
        new(FallenRim, EndingGroup.Fall, "The Rim Took Them", ["last_pawns", "cause"]),

        new(StorySoFar, EndingGroup.Open, "The Story So Far", Standing),
    ];

    private static readonly Dictionary<string, VideoEnding> ById = All.ToDictionary(e => e.Id);

    public static VideoEnding Get(string id) =>
        ById.TryGetValue(id, out var e) ? e : throw new ArgumentException($"No ending card '{id}'.", nameof(id));

    public static bool TryGet(string id, out VideoEnding? ending) => ById.TryGetValue(id, out ending);

    /// <summary>The card for one of the mod's endings (<see cref="EmpireEnding"/>, <see cref="ChoirEnding"/>,
    /// <see cref="WarEnding"/>). <paramref name="rivalDestroyed"/>: the story ended in the War in Heaven, with the rival
    /// power destroyed (the epilogue case's <c>Rival</c> is set). Null for a string that isn't an ending.</summary>
    public static VideoEnding? ForMod(string ending, bool rivalDestroyed) => ending switch
    {
        EmpireEnding.Imperial => Get(rivalDestroyed ? ImperialWar : Imperial),
        ChoirEnding.Choral => Get(rivalDestroyed ? ChoralWar : Choral),
        EmpireEnding.Independence => Get(rivalDestroyed ? IndependenceWar : Independence),
        WarEnding.IndependenceTotal => Get(IndependenceTotal),
        EmpireEnding.Resistance => Get(Resistance),
        ChoirEnding.Silenced => Get(Silenced),
        _ => null,
    };

    public static VideoEnding ForVanilla(VanillaEnding ending) => Get(ending switch
    {
        VanillaEnding.ShipLaunch => ShipLaunch,
        VanillaEnding.RoyalAscent => RoyalAscent,
        VanillaEnding.Archonexus => Archonexus,
        VanillaEnding.VoidEmbraced => VoidEmbraced,
        VanillaEnding.VoidDisrupted => VoidDisrupted,
        VanillaEnding.Cerebrex => Cerebrex,
        _ => throw new ArgumentOutOfRangeException(nameof(ending)),
    });

    public static VideoEnding ForFall(FallCause cause) => Get(cause switch
    {
        FallCause.Empire => FallenEmpire,
        FallCause.Choir => FallenChoir,
        FallCause.Nemesis => FallenNemesis,
        FallCause.Raid => FallenRaid,
        FallCause.Captured => FallenCaptured,
        FallCause.Rim => FallenRim,
        _ => throw new ArgumentOutOfRangeException(nameof(cause)),
    });
}
