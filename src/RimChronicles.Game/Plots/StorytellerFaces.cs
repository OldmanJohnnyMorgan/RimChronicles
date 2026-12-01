using LudeonTK;
using RimChronicles.Core.Plots;
using RimChronicles.Core.Plots.Faces;
using RimChronicles.Core.Plots.Nemesis;
using RimWorld;
using Verse;

namespace RimChronicles.Game.Plots;

/// <summary>
/// Faces in the storyteller's raids (docs/SPEC-storyteller-faces): while a storyteller raid executes, the patches in
/// <c>StorytellerFacesPatches</c> open a scope for it; just before it arrives, a ready plot character of its faction
/// may join (<see cref="FaceRules"/>); the raid letter names them; once the raid is on the map, the plot takes it as its
/// raid beat. Nothing here is saved: a face lives for one raid's execution. Main thread only.
/// </summary>
public static class StorytellerFaces
{
    private sealed record Joined(FaceCandidate Face, Pawn Pawn, string Line);

    [ThreadStatic]
    private static bool _ours;

    private static IncidentParms? _scope;
    private static Joined? _joined;
    private static int _lastFaceDay = -1;
    private static bool _forceNext;

    /// <summary>Runs <paramref name="fire"/> (a raid Rim Chronicles starts itself) so no face joins it.</summary>
    public static bool Ours(Func<bool> fire)
    {
        var was = _ours;
        _ours = true;
        try
        {
            return fire();
        }
        finally
        {
            _ours = was;
        }
    }

    /// <summary>A storyteller raid starts executing.</summary>
    public static void Open(IncidentParms parms)
    {
        _scope = RimChroniclesMod.Settings.StorytellerFaces && !_ours ? parms : null;
        _joined = null;
    }

    /// <summary>The raid's pawns are about to arrive: a face may join them, arriving the same way.</summary>
    public static void BeforeArrive(List<Pawn> pawns, IncidentParms parms)
    {
        if (_scope != parms || _joined is not null || RimChroniclesGameComponent.Current is not { } component || parms.faction is not { } faction)
        {
            return;
        }

        var today = GenDate.DaysPassed;
        var raid = new RaidInfo(faction.Name, parms.raidStrategy?.defName ?? "", pawns.Count,
            HomeMap: parms.target is Map { IsPlayerHome: true }, Hostile: faction.HostileTo(Faction.OfPlayer), Quest: parms.quest is not null);
        if (FaceRules.Pick(Candidates(component, today), raid, Rand.Value, today, _lastFaceDay, _forceNext) is not { } face
            || component.Tracked(face.PawnId) is not { } pawn || Unavailable(pawn) is not null)
        {
            return;
        }

        if (Find.WorldPawns.Contains(pawn))
        {
            Find.WorldPawns.RemovePawn(pawn); // as vanilla does when it brings a world pawn into a raid
        }

        pawns.Add(pawn);
        _joined = new Joined(face, pawn, LetterLine(component, face));
    }

    /// <summary>The raid letter's extra line, if a face joined this raid.</summary>
    public static string? LetterLine(IncidentParms parms) => _scope == parms ? _joined?.Line : null;

    /// <summary>The raid has executed: the plot takes it as its beat. Always closes the scope.</summary>
    public static void Close(IncidentParms parms, bool executed)
    {
        if (_scope != parms)
        {
            return;
        }

        var joined = _joined;
        _scope = null;
        _joined = null;
        if (joined is null || RimChroniclesGameComponent.Current is not { } component)
        {
            return;
        }

        if (!executed || !joined.Pawn.Spawned && joined.Pawn.ParentHolder is null)
        {
            if (!joined.Pawn.Dead && !Find.WorldPawns.Contains(joined.Pawn) && !joined.Pawn.Spawned && joined.Pawn.ParentHolder is null)
            {
                Find.WorldPawns.PassToWorld(joined.Pawn); // the raid fell through: back to the world, unharmed
            }

            return;
        }

        var today = GenDate.DaysPassed;
        _lastFaceDay = today;
        _forceNext = false;
        Plot? plot;
        NemesisStep step;
        if (joined.Face.Kind == FaceKind.Nemesis)
        {
            plot = component.Plots.Active.FirstOrDefault(p => p.Id == joined.Face.PlotId);
            step = plot is null ? NemesisStep.Raid : NemesisArc.NextStep(plot);
        }
        else
        {
            plot = component.Grudges.Grudges.FirstOrDefault(g => g.KillerId == joined.Face.GrudgeKillerId && g.Escaped && g.PlotId.Length == 0) is { } grudge
                   && PlotTemplateDef.Find(NemesisPlot.TemplateId) is { } template
                ? NemesisTracker.SeedFor(component, template, grudge, today)
                : null;
            step = NemesisStep.Raid;
            if (plot is not null)
            {
                plot.SetFact(NemesisArc.Place, NemesisBeats.SightingPlace(joined.Pawn));
                component.Plots.Advance(plot, NemesisArc.BeatAfter(NemesisStep.Sighting), today, 0, "the raider came back with a storyteller raid");
            }
        }

        if (plot is null)
        {
            return;
        }

        NemesisBeats.RaidJoined(component, plot, step, today);
        component.Plots.Record(new DirectorDecision
        {
            Day = today, PlotId = plot.Id, Options = "", Choice = $"{step}:{joined.Face.Name}",
            Reason = $"{joined.Face.Name} rode with a storyteller raid", Source = "Storyteller",
        });
        if (Prefs.DevMode)
        {
            Log.Message($"[Rim Chronicles] Storyteller raid: {joined.Face.Name} ({joined.Face.Kind}) joined; {plot.Id} took it as {step}.");
        }
    }

    /// <summary>Why a pawn can't ride in a raid now, or null when it can: alive, in the world, free, not hurt down.</summary>
    private static string? Unavailable(Pawn pawn) => pawn switch
    {
        { Dead: true } or { Destroyed: true } => "dead",
        { Spawned: true } => "on a map",
        { IsPrisoner: true } => "a prisoner",
        { Downed: true } => "downed",
        _ when PawnUtility.IsKidnappedPawn(pawn) => "kidnapped",
        _ when !Find.WorldPawns.Contains(pawn) => "not in the world (in a caravan or away)",
        { Faction: null or { IsPlayer: true } } => "no raiding faction",
        _ => null,
    };

    /// <summary>Every plot character who could ride in a raid, with why each can't yet.</summary>
    public static List<FaceCandidate> Candidates(RimChroniclesGameComponent component, int today)
    {
        var list = new List<FaceCandidate>();
        var settings = RimChroniclesMod.Settings;
        if (PlotTemplateDef.Find(NemesisPlot.TemplateId) is not { } template)
        {
            return list;
        }

        var minGap = StoryIntensity.Scale(template.MinGapDays, settings.StoryIntensity);
        foreach (var plot in component.Plots.Active.Where(p => p.Template == NemesisPlot.TemplateId))
        {
            var pawn = component.Tracked(plot.Fact(NemesisPlot.NemesisId) ?? "");
            var why = pawn is null ? "not tracked" : Unavailable(pawn) ?? FaceRules.NemesisNotReady(plot, minGap, today);
            list.Add(new FaceCandidate(FaceKind.Nemesis, pawn?.ThingID ?? "", plot.Fact(NemesisPlot.NemesisName) ?? "?", pawn?.Faction?.Name ?? "",
                plot.StartDay, why, PlotId: plot.Id));
        }

        var cannotStart = !settings.ArcEnabled(NemesisPlot.TemplateId) ? "Nemesis plots are off"
            : component.Plots.CannotStart(template, today, PlotTemplateDef.Find, settings.StoryIntensity);
        var ledger = component.Grudges;
        var open = ledger.Grudges
            .Where(g => g.Escaped && g.PlotId.Length == 0 && !ledger.Grudges.Any(o => o.KillerId == g.KillerId && o.PlotId.Length > 0))
            .OrderByDescending(g => GrudgeLedger.Strength(g, today)).ThenBy(g => g.Day)
            .GroupBy(g => g.KillerId).Select(g => g.First())
            .ToList();
        for (var i = 0; i < open.Count; i++)
        {
            var g = open[i];
            var pawn = component.Tracked(g.KillerId);
            var why = cannotStart ?? (pawn is null ? "not tracked" : Unavailable(pawn));
            list.Add(new FaceCandidate(FaceKind.ReturningRaider, g.KillerId, g.KillerName, pawn?.Faction?.Name ?? g.KillerFaction, i, why,
                GrudgeKillerId: g.KillerId));
        }

        return list;
    }

    private static string LetterLine(RimChroniclesGameComponent component, FaceCandidate face)
    {
        var colony = Faction.OfPlayer.Name;
        if (face.Kind == FaceKind.Nemesis && component.Plots.Active.FirstOrDefault(p => p.Id == face.PlotId) is { } plot)
        {
            return $"{face.Name} rides with them: the raider who {NemesisLetters.Facts.From(plot, colony).Deed}.";
        }

        var grudge = component.Grudges.Grudges.FirstOrDefault(g => g.KillerId == face.GrudgeKillerId);
        var deed = grudge is null ? "escaped the colony before"
            : grudge.Kind == GrudgeKind.Killed ? $"killed {grudge.VictimName} and got away"
            : $"took {grudge.VictimName}'s {grudge.Part} and got away";
        return $"{face.Name} rides with them: the raider who {deed}.";
    }

    [DebugAction("Rim Chronicles", "Faces: show candidates", allowedGameStates = AllowedGameStates.Playing)]
    public static void DevShow()
    {
        if (RimChroniclesGameComponent.Current is not { } component)
        {
            return;
        }

        var today = GenDate.DaysPassed;
        var lines = new List<string>
        {
            $"Faces in the storyteller's raids: {(RimChroniclesMod.Settings.StorytellerFaces ? "on" : "off")}. Last face on day {_lastFaceDay}."
            + (_forceNext ? " The next eligible raid brings a face." : ""),
            $"A raid qualifies if it attacks right away ({string.Join(", ", FaceRules.Strategies)}) with {FaceRules.MinRaiders}+ raiders.",
            "",
        };
        var candidates = Candidates(component, today);
        lines.AddRange(candidates.Select(c => $"  {c.Kind}: {c.Name} of {(c.Faction.Length > 0 ? c.Faction : "?")}: {c.NotReady ?? "ready"}"));
        if (candidates.Count == 0)
        {
            lines.Add("  no nemesis and no escaped grudge raider");
        }

        Find.WindowStack.Add(new Dialog_MessageBox(string.Join("\n", lines)));
    }

    [DebugAction("Rim Chronicles", "Faces: next raid brings a face", allowedGameStates = AllowedGameStates.Playing)]
    public static void DevForceNext()
    {
        _forceNext = true;
        Messages.Message("Rim Chronicles: the next storyteller raid that qualifies brings a face, if one is ready.", MessageTypeDefOf.NeutralEvent, historical: false);
    }
}
