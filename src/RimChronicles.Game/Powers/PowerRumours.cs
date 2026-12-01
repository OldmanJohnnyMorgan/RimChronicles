using RimChronicles.Core.Plots;
using RimChronicles.Core.Powers;
using RimChronicles.Game.Engine;
using RimChronicles.Game.Plots;
using RimWorld;
using Verse;

namespace RimChronicles.Game.Powers;

/// <summary>A stirring power's rumour, told the day it happens (pacing pass, 2026-12-01): as news for the next bulletin, and
/// as a short letter the model narrates (template fallback). Main thread only.</summary>
public static class PowerRumours
{
    /// <summary>Tells today's rumour, if one is due: <paramref name="name"/> is the power's name (its faction may not exist
    /// yet), <paramref name="neighbours"/> the factions it may reach for.</summary>
    public static void TryTell(RimChroniclesGameComponent component, Power power, string name, IReadOnlyList<string> neighbours, Plot? plot, Faction? faction)
    {
        var saga = component.SagaOf(power);
        var today = GenDate.DaysPassed;
        if (saga.Rumour(today, name, neighbours, n => Rand.Range(0, n), Rand.RangeInclusive(PowerSaga.MinRumourGapDays, PowerSaga.MaxRumourGapDays)) is not { } rumour)
        {
            return;
        }

        component.News.Add(new Core.News.NewsEvent(today, power.NewsKind, rumour.NewsText, name));
        var colony = Faction.OfPlayer.Name;
        var letter = RumourLetters.Case(power, name, rumour.NewsText, colony);
        var (label, template) = RumourLetters.Template(letter, colony);
        PlotNarrator.Write(component, letter, colony, template, text =>
        {
            plot?.Tell(GenDate.DaysPassed, label, text);
            StoryLetters.Send(label, text, LetterDefOf.NeutralEvent, null, faction);
        });
    }
}
