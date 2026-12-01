using RimChronicles.Core.Crisis;
using RimChronicles.Core.Empire;
using RimChronicles.Core.Plots.Nemesis;
using RimChronicles.Core.Powers;
using RimChronicles.Core.Snapshots;
using RimChronicles.Core.Video;
using RimChronicles.Game.Crisis.Operations;
using RimChronicles.Game.Powers;
using RimWorld;
using Verse;

namespace RimChronicles.Game.Video;

/// <summary>
/// Records how each book of the colony's story ends (video plan V2): the mod's victories, vanilla's endings and the
/// colony's fall, as <see cref="GameEnd"/> records in <see cref="RimChroniclesGameComponent.Endings"/>, and the
/// colonists' losses on the way. The chronicle writer (V4) and the export (V5) read them. Main thread only; called from
/// guarded patches.
/// </summary>
public static class EndingRecorder
{
    private static int _devDepth;

    /// <summary>Endings recorded inside this scope are Dev Mode endings (R4). Wrap every Dev Mode action that ends a
    /// story in it.</summary>
    public static IDisposable Dev()
    {
        _devDepth++;
        return new DevScope();
    }

    private sealed class DevScope : IDisposable
    {
        private bool _done;

        public void Dispose()
        {
            if (!_done)
            {
                _done = true;
                _devDepth--;
            }
        }
    }

    /// <summary>Dev Mode is behind this: inside <see cref="Dev"/>, or god mode is on.</summary>
    public static bool IsDev => _devDepth > 0 || DebugSettings.godMode;

    public static string PawnId(Pawn pawn) => $"pawn-{pawn.thingIDNumber}";

    public static string FactionId(Faction faction) => $"faction-{faction.loadID}";

    // ---- Endings ----

    /// <summary>One of the mod's endings, from its epilogue (every mod ending goes through
    /// <see cref="Empire.EmpireEndings.Epilogue"/>).</summary>
    /// <returns>The record, if this ending sealed the book (to keep the epilogue in once it's written).</returns>
    public static GameEnd? Mod(RimChroniclesGameComponent component, EpilogueCase c)
    {
        var rivalDestroyed = c.Rival is not null;
        if (VideoEndings.ForMod(c.Ending, rivalDestroyed) is not { } card)
        {
            return null;
        }

        var war = component.War;
        var end = New(component, card.Id);
        end.ModEnding = c.Ending;
        end.Meaning = EpilogueTask.Meaning(c, Faction.OfPlayer.Name);
        if (rivalDestroyed)
        {
            end.Rival = c.Ending switch
            {
                EmpireEnding.Imperial => Power.Choir.Id,
                Core.Choir.ChoirEnding.Choral => Power.Empire.Id,
                _ => war.Destroyed.FirstOrDefault() ?? "",
            };
            if (card.Id == VideoEndings.IndependenceWar)
            {
                end.Survivor = Power.All.FirstOrDefault(p => !war.IsDestroyed(p))?.Id ?? "";
            }
        }

        return Seal(component, end) ? end : null;
    }

    /// <summary>One of vanilla's endings, as its credits are about to show.</summary>
    public static void Vanilla(RimChroniclesGameComponent component, VanillaEnding ending, Pawn? pawn = null, string cerebrex = "")
    {
        var end = New(component, VideoEndings.ForVanilla(ending).Id);
        end.Pawn = pawn is null ? "" : PawnId(pawn);
        end.Cerebrex = cerebrex;
        var standing = end.PowersStanding.Select(id => Power.All.FirstOrDefault(p => p.Id == id) is { } p && PowerFactions.Of(p) is { } f ? f.Name : null)
            .OfType<string>().ToList();
        end.Meaning = EndingText.Meaning(end.Card, Faction.OfPlayer.Name, pawn?.LabelShort, standing);
        Seal(component, end);
    }

    /// <summary>The colony fell: vanilla's game over came (no free colonist left). <paramref name="anyFate"/> (Dev Mode's
    /// record-only fall) counts colonists who are still alive and free.</summary>
    public static void Fall(RimChroniclesGameComponent component, bool anyFate = false)
    {
        var fates = component.Endings.Fates.Last(anyFate ? _ => true : StillLost);
        var (power, faction) = FinalOperation();
        var end = GameEnd.ForFall(fates, power, faction);
        Stamp(component, end);
        end.Dev |= fates.Any(f => f.Dev);
        if (Seal(component, end))
        {
            Eulogy.Write(component, end);
        }
    }

    /// <summary>New wanderers took up a fallen colony: the next book begins.</summary>
    public static void NewWanderers(RimChroniclesGameComponent component)
    {
        if (component.Endings.NewBook())
        {
            ChronicleDriver.Write(component, (log, tick, day) =>
                [log.Book(tick, day, "NewBook", "", $"New wanderers took up {Faction.OfPlayer.Name}: book {component.Endings.Book} begins.")]);
            Log.Message($"[Rim Chronicles] New wanderers: the colony's story goes on as book {component.Endings.Book}.");
        }
    }

    private static GameEnd New(RimChroniclesGameComponent component, string card)
    {
        var end = new GameEnd { Card = card };
        Stamp(component, end);
        return end;
    }

    private static void Stamp(RimChroniclesGameComponent component, GameEnd end)
    {
        end.Tick = Find.TickManager.TicksGame;
        end.Day = GenDate.DaysPassed;
        end.Dev = IsDev;
        end.PowersStanding = Power.All.Where(p => Standing(component, p)).Select(p => p.Id).ToList();
        end.Roster = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Select(PawnId).ToList();
    }

    private static bool Standing(RimChroniclesGameComponent component, Power power) =>
        component.SagaOf(power).State is PowerState.Awakened or PowerState.Ascendant or PowerState.Broken && !component.War.IsDestroyed(power);

    private static bool Seal(RimChroniclesGameComponent component, GameEnd end)
    {
        if (component.Endings.Record(end))
        {
            Log.Message($"[Rim Chronicles] Ending card: {end.Describe()}");
            WriteSealed(component, end);
            ChronicleDriver.Write(component, (log, tick, day) =>
                [log.Book(tick, day, "Sealed", end.Card, $"Book {end.Book} of {Faction.OfPlayer.Name} ended: {end.CardTitle}.", end.Dev)]);
            if (end.Dev)
            {
                Messages.Message($"Rim Chronicles: ending card {end.CardTitle} recorded.", MessageTypeDefOf.NeutralEvent, historical: false);
            }

            return true;
        }

        Log.Message($"[Rim Chronicles] Ending {end.Card} not recorded: book {component.Endings.Book} already ended as {component.Endings.Sealed?.Card ?? "?"} (afterword).");
        return false;
    }

    /// <summary>Writes the book's <c>sealed.json</c> beside the chronicle (again once its epilogue is written).</summary>
    public static void WriteSealed(RimChroniclesGameComponent component, GameEnd end)
    {
        if (!component.Chronicle.Started)
        {
            return;
        }

        var json = SealedFile.Build(end, Engine.GameDates.Of(end.Day), end.Meaning, end.Roster, end.Memorial);
        ChronicleFiles.Write(Path.Combine(ChronicleFiles.FolderOf(component.Chronicle.ColonyId), SealedFile.FileName(end.Book)),
            json.ToJsonString(ChronicleExport.Indented));
    }

    /// <summary>Keeps an epilogue or eulogy in its record and rewrites <c>sealed.json</c> with it.</summary>
    public static Action<string, string, string> Keeper(RimChroniclesGameComponent component, GameEnd end) => (text, source, prompt) =>
    {
        end.KeepEpilogue(text, source, prompt);
        WriteSealed(component, end);
    };

    /// <summary>The pawn with this <c>pawn-*</c> id, living or dead, or null.</summary>
    public static Pawn? FindPawn(string id) =>
        id.StartsWith("pawn-", StringComparison.Ordinal) && int.TryParse(id.AsSpan(5), out var n)
            ? PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead.FirstOrDefault(p => p.thingIDNumber == n)
            : null;

    /// <summary>The faction with this <c>faction-*</c> id, or null.</summary>
    public static Faction? FindFaction(string id) =>
        id.StartsWith("faction-", StringComparison.Ordinal) && int.TryParse(id.AsSpan(8), out var n)
            ? Find.FactionManager.AllFactions.FirstOrDefault(f => f.loadID == n)
            : null;

    /// <summary>The power whose final operation (the Final Assault or Final Chorus) is on any map, and its faction.</summary>
    private static (string? Power, string? Faction) FinalOperation()
    {
        foreach (var map in Find.Maps)
        {
            foreach (var lord in map.lordManager.lords)
            {
                if (lord.LordJob is LordJob_RcOperation { operation: CrisisOperations.FinalAssault or CrisisOperations.FinalChorus } job)
                {
                    return (job.power, lord.faction is { } f ? FactionId(f) : null);
                }
            }
        }

        return (null, null);
    }

    /// <summary>Not a free colonist of the player any more (dead, taken, gone).</summary>
    private static bool StillLost(string pawnId) =>
        !PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Any(p => p.IsFreeColonist && PawnId(p) == pawnId);

    // ---- Losses ----

    public static void Killed(RimChroniclesGameComponent component, Pawn pawn, DamageInfo? dinfo, Hediff? culprit)
    {
        var record = Record(pawn, Fate.Died);
        if (dinfo?.Instigator is Pawn killer)
        {
            record.Fate = Fate.Killed;
            Blame(component, record, killer);
        }

        else if (dinfo?.Instigator?.Faction is { } faction && faction != Faction.OfPlayer)
        {
            record.Fate = Fate.Killed; // a turret, a mortar shell, a trap
            record.By = Culprit(faction);
            record.Faction = FactionId(faction);
        }

        record.Cause = culprit?.def switch
        {
            null => dinfo is null ? RimCause.Unknown : RimCause.Accident,
            var d when d == HediffDefOf.Malnutrition => RimCause.Hunger,
            var d when d == HediffDefOf.Hypothermia => RimCause.Cold,
            var d when d == HediffDefOf.Heatstroke => RimCause.Heat,
            { makesSickThought: true } => RimCause.Disease,
            _ => RimCause.Unknown,
        };
        if (record.Fate == Fate.Killed && record.By == Core.Video.Culprit.None)
        {
            record.Fate = Fate.Died; // killed by a colonist or a friend: no one to blame for the fall
        }

        Lost(component, pawn, record);
    }

    public static void Kidnapped(RimChroniclesGameComponent component, Pawn pawn, Pawn? kidnapper, Faction? by)
    {
        var record = Record(pawn, Fate.Kidnapped);
        if (kidnapper is not null)
        {
            Blame(component, record, kidnapper);
        }
        else if (by is not null)
        {
            record.By = Culprit(by);
            record.Faction = FactionId(by);
        }

        Lost(component, pawn, record);
    }

    public static void Left(RimChroniclesGameComponent component, Pawn pawn, Faction? to)
    {
        var record = Record(pawn, Fate.Left);
        if (to is not null && Culprit(to) == Core.Video.Culprit.Choir)
        {
            record.Fate = Fate.Converted; // joined the Choir
            record.By = Core.Video.Culprit.Choir;
            record.Faction = FactionId(to);
        }

        Lost(component, pawn, record);
    }

    /// <summary>Keeps the loss for the fall, and writes it to the chronicle.</summary>
    private static void Lost(RimChroniclesGameComponent component, Pawn pawn, FateRecord record)
    {
        component.Endings.Fates.Add(record);
        if (record.Fate is Fate.Killed or Fate.Died)
        {
            component.Endings.Died(record.Pawn);
        }

        var phrase = Eulogy.FatePhrase(record) ?? "was lost";
        var kind = record.Fate switch
        {
            Fate.Killed or Fate.Died => "Death",
            Fate.Captured or Fate.Kidnapped => "Kidnapped",
            Fate.Converted => "Converted",
            _ => "Departure",
        };
        var factions = record.Faction.Length > 0 ? new[] { record.Faction } : null;
        ChronicleDriver.Write(component, (log, tick, day) =>
            [log.Event(tick, day, kind, kind == "Death" ? "death" : "negative", $"{pawn.LabelShort} {phrase}.", [record.Pawn], factions, priority: true, dev: record.Dev)]);
    }

    private static FateRecord Record(Pawn pawn, Fate fate) =>
        new() { Pawn = PawnId(pawn), Tick = Find.TickManager.TicksGame, Fate = fate, Dev = IsDev };

    private static void Blame(RimChroniclesGameComponent component, FateRecord record, Pawn by)
    {
        if (by.RaceProps.Animal && by.Faction is null)
        {
            record.By = Core.Video.Culprit.Animal;
            return;
        }

        if (by.Faction is { } faction && faction != Faction.OfPlayer)
        {
            record.By = Culprit(faction);
            record.Faction = FactionId(faction);
        }

        if (component.Plots.Active.FirstOrDefault(p => p.Template == NemesisPlot.TemplateId && p.Fact(NemesisPlot.NemesisId) == by.ThingID) is not null)
        {
            record.ByNemesis = true;
            record.Nemesis = PawnId(by);
            if (record.By == Core.Video.Culprit.None)
            {
                record.By = Core.Video.Culprit.Faction;
            }
        }
    }

    private static Culprit Culprit(Faction faction) =>
        faction == PowerFactions.Of(Power.Empire) ? Core.Video.Culprit.Empire
        : faction == PowerFactions.Of(Power.Choir) ? Core.Video.Culprit.Choir
        : faction == Faction.OfPlayer ? Core.Video.Culprit.None
        : Core.Video.Culprit.Faction;
}
