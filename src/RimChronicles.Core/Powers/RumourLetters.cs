using RimChronicles.Core.Snapshots;

namespace RimChronicles.Core.Powers;

/// <summary>
/// The stirring's rumours as letters (pacing pass, 2026-12-01): each rumour reaches the colony the day it starts, as a
/// short letter the model rewrites through the plot-letter task, instead of only in a bulletin days later. The template
/// is the fallback (rule 7).
/// </summary>
public static class RumourLetters
{
    public const string Step = "Rumour";
    public const string FactionFact = "power";
    public const string RumourFact = "rumour";

    /// <summary>The letter case for one rumour. The colony is the protagonist: no colonist owns a power's stirring.</summary>
    public static PlotLetterCase Case(Power power, string faction, string rumour, string colony) => new()
    {
        Template = power.PlotTemplateId,
        Step = Step,
        Protagonist = colony,
        Facts = new Dictionary<string, string> { [FactionFact] = faction, [RumourFact] = rumour },
    };

    /// <summary>True for a power plot's rumour case.</summary>
    public static bool Handles(PlotLetterCase c) => c.Step == Step && Power.All.Any(p => p.PlotTemplateId == c.Template);

    public static (string Label, string Text) Template(PlotLetterCase c, string colony)
    {
        var faction = c.Facts.TryGetValue(FactionFact, out var f) ? f : "";
        var rumour = c.Facts.TryGetValue(RumourFact, out var r) && r.Length > 0 ? char.ToUpperInvariant(r[0]) + r[1..] : "";
        return c.Template == Power.Choir.PlotTemplateId
            ? ($"Rumour: {faction}",
                $"A traveller passing through {colony} speaks of something waking in the old places. {rumour}.\n\n"
                + $"No one in {colony} can say yet what it means, or what it wants. But the hum, if it is real, is getting closer.")
            : ($"Rumour: {faction}",
                $"A trader passing through {colony} brings word from the wider rim. {rumour}.\n\n"
                + $"No one in {colony} can say yet what {faction} wants. But the colony would do well to watch the roads.");
    }

    /// <summary>The arc, as the plot-letter prompt describes it.</summary>
    public static string Arc(string template) => template == Power.Choir.PlotTemplateId
        ? "The Hollow Choir: an old power of mechanitors and their mechs is stirring. It hasn't shown itself yet."
        : "The Awakened Empire: the Empire is stirring and reaching out across the rim. It hasn't come to the colony yet.";

    public const string Purpose =
        "A rumour, before the power shows itself: unconfirmed news carried by a passer-by. It should feel like distant thunder: "
        + "a warning, not an attack.";
}
