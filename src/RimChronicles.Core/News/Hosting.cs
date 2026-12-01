using RimChronicles.Core.Persistence;

namespace RimChronicles.Core.News;

/// <summary>How a hosting ended.</summary>
public enum HostingOutcome
{
    /// <summary>Still offered, or under way.</summary>
    Pending,

    /// <summary>She stayed her days and left safe: a glowing review.</summary>
    Hosted,

    /// <summary>Hurt, downed, arrested or killed while the colony hosted her: a negative editorial.</summary>
    Failed,

    /// <summary>The colony sent her away early: a negative editorial.</summary>
    Cancelled,

    /// <summary>The colony let the offer lapse: a hostile editorial.</summary>
    Refused,

    /// <summary>It came to nothing (she couldn't come, or the colony killed her, which Silent Press answers instead).</summary>
    Void,
}

/// <summary>One visit as a field report, kept for the bulletins and, later, the video production.</summary>
public sealed class FieldReport : IArchivable
{
    public int OfferDay = -1;
    public int StartDay = -1;
    public int EndDay = -1;
    public string Reporter = "";
    public string Outlet = "";
    public string Colony = "";
    public HostingOutcome Outcome = HostingOutcome.Pending;

    /// <summary>What happened during the stay, in plain words, oldest first ("A raid hit the colony on day 52").</summary>
    public List<string> Moments = [];

    public void Expose(IArchive archive)
    {
        archive.Value(ref OfferDay, "offerDay", -1);
        archive.Value(ref StartDay, "startDay", -1);
        archive.Value(ref EndDay, "endDay", -1);
        archive.Value(ref Reporter, "reporter", "");
        archive.Value(ref Outlet, "outlet", "");
        archive.Value(ref Colony, "colony", "");
        archive.Value(ref Outcome, "outcome", HostingOutcome.Pending);
        archive.Strings(ref Moments, "moments");
        Reporter ??= "";
        Outlet ??= "";
        Colony ??= "";
        Moments ??= [];
    }
}

/// <summary>
/// The reporter's visit as a hosting quest (2026-12-01): the outlet asks the colony to host its correspondent for a
/// couple of days. Hosting her well earns a glowing review; failing her or sending her away, a negative editorial;
/// refusing, a hostile one. Each sets the voice of the next few bulletins through the reporter's persona (no prompt
/// change), and the visit is kept as a <see cref="FieldReport"/>.
/// </summary>
public static class Hosting
{
    public const int StayDays = 2;

    /// <summary>Days the offer stands; letting it lapse is refusing.</summary>
    public const int OfferDays = 2;

    public const int MaxReportsKept = 20;

    /// <summary>The bulletins written in the editorial's voice.</summary>
    public static int ToneBulletins(HostingOutcome outcome) => outcome switch
    {
        HostingOutcome.Hosted => 2,
        HostingOutcome.Failed or HostingOutcome.Cancelled => 2,
        HostingOutcome.Refused => 3,
        _ => 0,
    };

    /// <summary>Goodwill with the reporter's faction.</summary>
    public static int Goodwill(HostingOutcome outcome) => outcome switch
    {
        HostingOutcome.Hosted => 5,
        HostingOutcome.Failed or HostingOutcome.Cancelled => -5,
        HostingOutcome.Refused => -10,
        _ => 0,
    };

    /// <summary>The bulletins' persona after the visit: the reporter's usual voice, turned by how the colony treated her.</summary>
    public static string Persona(HostingOutcome outcome, string basePersona, string colony, string pronoun) => outcome switch
    {
        HostingOutcome.Hosted => $"{basePersona}, but openly warm about {colony} after a good stay there",
        HostingOutcome.Failed => $"{basePersona}, and sour about {colony}, where {pronoun} was let down as a guest",
        HostingOutcome.Cancelled => $"{basePersona}, and cutting about {colony}, which sent {Object(pronoun)} away early",
        HostingOutcome.Refused => $"openly hostile to {colony}, which turned {Object(pronoun)} away; sarcastic, and quick to doubt the colony's every claim",
        _ => basePersona,
    };

    /// <summary>The editorial, as a news item for the next bulletin.</summary>
    public static string Editorial(HostingOutcome outcome, string reporter, string outlet, string colony, string pronoun) => outcome switch
    {
        HostingOutcome.Hosted => $"{reporter} of {outlet} came back from {StayDays} days at {colony} with a glowing review of the colony and its people",
        HostingOutcome.Failed => $"{reporter} of {outlet} came back from {colony} in a bad way, and {Possessive(pronoun)} editorial does not spare the colony",
        HostingOutcome.Cancelled => $"{colony} sent {reporter} of {outlet} away in the middle of {Possessive(pronoun)} stay, and {Possessive(pronoun)} editorial is not kind",
        HostingOutcome.Refused => $"{colony} refused to host {reporter} of {outlet}; {Possessive(pronoun)} editorial calls the colony closed, suspicious and probably hiding something",
        _ => "",
    };

    /// <summary>The offer's letter text.</summary>
    public static string OfferText(string reporter, string outlet, string colony, string pronoun) =>
        $"{outlet} asks {colony} to host its correspondent, {reporter}, for {StayDays} days. {Cap(pronoun)}'ll walk in, look around, eat what "
        + $"the colony eats and talk to whoever will talk to {Object(pronoun)}.\n\n"
        + $"Keep {Object(pronoun)} safe and let {Object(pronoun)} leave in {Possessive(pronoun)} own time, and {outlet} will print a glowing review. "
        + $"If the colony hurts {Object(pronoun)}, arrests {Object(pronoun)} or sends {Object(pronoun)} away early, the editorial will be negative. Refuse, and it will be hostile.";

    public static string Object(string pronoun) => pronoun switch { "he" => "him", "she" => "her", _ => "them" };

    public static string Possessive(string pronoun) => pronoun switch { "he" => "his", "she" => "her", _ => "their" };

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
