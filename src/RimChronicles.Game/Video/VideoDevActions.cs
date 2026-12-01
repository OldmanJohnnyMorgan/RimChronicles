using LudeonTK;
using RimChronicles.Core.Plots.Nemesis;
using RimChronicles.Core.Powers;
using RimChronicles.Core.Video;
using RimChronicles.Game.Powers;
using RimWorld;
using Verse;

namespace RimChronicles.Game.Video;

/// <summary>Dev Mode actions for the video endings (video plan V2): show what's recorded, record any card, make the
/// colony fall by each cause through vanilla's real game over, and clear the record for another test.</summary>
public static class VideoDevActions
{
    private const string Category = "Rim Chronicles";

    [DebugAction(Category, "Video: show endings", allowedGameStates = AllowedGameStates.Playing)]
    public static void Show()
    {
        if (RimChroniclesGameComponent.Current is not { } component)
        {
            return;
        }

        var book = component.Endings;
        var ends = book.Ends.Count == 0 ? "none yet" : string.Join("\n", book.Ends.Select(e => e.Describe()));
        var fates = book.Fates.Records.Count == 0 ? "none"
            : string.Join("\n", book.Fates.Records.Select(f => $"tick {f.Tick}: {f.Pawn} {f.Fate} by {f.By} {f.Faction}{(f.ByNemesis ? $" (nemesis {f.Nemesis})" : "")} cause {f.Cause}{(f.Dev ? " (dev)" : "")}"));
        Find.WindowStack.Add(new Dialog_MessageBox($"Book {book.Book}: {(book.Sealed is { } s ? $"sealed as {s.CardTitle}" : "open")}\n\nEndings:\n{ends}\n\nRecent losses:\n{fates}"));
    }

    /// <summary>Records any card at once, with no effect on the game: checks the card ids and the log line.</summary>
    [DebugAction(Category, "Video: record an ending card", allowedGameStates = AllowedGameStates.Playing)]
    public static List<DebugActionNode> RecordCard() => VideoEndings.All.Where(e => e.Group != EndingGroup.Open)
        .Select(card => new DebugActionNode($"{card.Id} ({card.Title})", DebugActionType.Action, () =>
        {
            if (RimChroniclesGameComponent.Current is not { } component)
            {
                return;
            }

            using var dev = EndingRecorder.Dev();
            switch (card.Group)
            {
                case EndingGroup.Vanilla:
                    EndingRecorder.Vanilla(component, Enum.GetValues<VanillaEnding>().First(v => VideoEndings.ForVanilla(v) == card),
                        PawnsFinder.AllMaps_FreeColonists.FirstOrDefault(), card.Id == VideoEndings.Cerebrex ? "scavenged" : "");
                    break;
                case EndingGroup.Fall:
                    component.Endings.Fates.Records.Clear();
                    FallFates(component, Enum.GetValues<FallCause>().First(c => VideoEndings.ForFall(c) == card), kill: false);
                    EndingRecorder.Fall(component, anyFate: true); // the colonists are alive, so the next game-over check opens book 2
                    break;
                default:
                    var c = new Core.Snapshots.EpilogueCase
                    {
                        Ending = ModEnding(card.Id), Empire = "the Empire", Stance = "",
                        Rival = card.Id is VideoEndings.ImperialWar or VideoEndings.ChoralWar or VideoEndings.IndependenceWar ? "the rival" : null,
                        People = [], Events = [],
                    };
                    EndingRecorder.Mod(component, c);
                    break;
            }
        })).ToList();

    /// <summary>Kills every free colonist on the maps, then sets their fates to <paramref name="cause"/>: vanilla's real
    /// game over follows, and the fall is recorded when its letter comes.</summary>
    [DebugAction(Category, "Video: make the colony fall", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    public static List<DebugActionNode> Fall() => Enum.GetValues<FallCause>().Select(cause => new DebugActionNode(
        $"{cause} ({VideoEndings.ForFall(cause).Title})", DebugActionType.Action, () =>
        {
            if (RimChroniclesGameComponent.Current is { } component)
            {
                using var dev = EndingRecorder.Dev();
                FallFates(component, cause, kill: true);
                Messages.Message("Rim Chronicles: every colonist is gone. The fall is recorded when vanilla's game over letter comes (about 7 seconds at speed 1).",
                    MessageTypeDefOf.NeutralEvent, historical: false);
            }
        })).ToList();

    [DebugAction(Category, "Video: clear endings", allowedGameStates = AllowedGameStates.Playing)]
    public static void Clear()
    {
        if (RimChroniclesGameComponent.Current is { } component)
        {
            component.Endings.Ends.Clear();
            component.Endings.Fates.Records.Clear();
            component.Endings.Book = 1;
            Messages.Message("Rim Chronicles: video endings cleared; book 1 is open again.", MessageTypeDefOf.NeutralEvent, historical: false);
        }
    }

    private static string ModEnding(string card) => card switch
    {
        VideoEndings.Imperial or VideoEndings.ImperialWar => Core.Empire.EmpireEnding.Imperial,
        VideoEndings.Choral or VideoEndings.ChoralWar => Core.Choir.ChoirEnding.Choral,
        VideoEndings.Independence or VideoEndings.IndependenceWar => Core.Empire.EmpireEnding.Independence,
        VideoEndings.IndependenceTotal => Core.War.WarEnding.IndependenceTotal,
        VideoEndings.Resistance => Core.Empire.EmpireEnding.Resistance,
        _ => Core.Choir.ChoirEnding.Silenced,
    };

    /// <summary>Gives every free colonist a fate of <paramref name="cause"/>, killing them first if <paramref name="kill"/>.</summary>
    private static void FallFates(RimChroniclesGameComponent component, FallCause cause, bool kill)
    {
        var colonists = PawnsFinder.AllMaps_FreeColonists.ToList();
        if (kill)
        {
            foreach (var pawn in colonists)
            {
                pawn.Kill(null);
            }
        }

        var raiders = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => f.HostileTo(Faction.OfPlayer) && !f.def.hidden
            && f != PowerFactions.Of(Power.Empire) && f != PowerFactions.Of(Power.Choir));
        var nemesis = component.Plots.Active.FirstOrDefault(p => p.Template == NemesisPlot.TemplateId)?.Fact(NemesisPlot.NemesisId);
        var tick = Find.TickManager.TicksGame;
        foreach (var pawn in colonists)
        {
            var r = new FateRecord { Pawn = EndingRecorder.PawnId(pawn), Tick = tick, Dev = true };
            switch (cause)
            {
                case FallCause.Empire:
                    (r.Fate, r.By, r.Faction) = (Fate.Killed, Culprit.Empire, Id(PowerFactions.Of(Power.Empire)));
                    break;
                case FallCause.Choir:
                    (r.Fate, r.By, r.Faction) = (Fate.Converted, Culprit.Choir, Id(PowerFactions.Of(Power.Choir)));
                    break;
                case FallCause.Nemesis:
                    (r.Fate, r.By, r.Faction, r.ByNemesis) = (Fate.Killed, Culprit.Faction, Id(raiders), true);
                    r.Nemesis = nemesis is { } id && component.TrackedOrFind(id) is { } n ? EndingRecorder.PawnId(n) : "pawn-0";
                    break;
                case FallCause.Raid:
                    (r.Fate, r.By, r.Faction) = (Fate.Killed, Culprit.Faction, Id(raiders));
                    break;
                case FallCause.Captured:
                    (r.Fate, r.By, r.Faction) = (Fate.Kidnapped, Culprit.Faction, Id(raiders));
                    break;
                default:
                    (r.Fate, r.Cause) = (Fate.Died, RimCause.Hunger);
                    break;
            }

            component.Endings.Fates.Add(r);
        }
    }

    private static string Id(Faction? faction) => faction is null ? "" : EndingRecorder.FactionId(faction);
}
