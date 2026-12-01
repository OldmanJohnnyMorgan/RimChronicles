using System.Text.Json.Nodes;
using LudeonTK;
using RimChronicles.Core.Video;
using RimChronicles.Game.Engine;
using RimWorld;
using Verse;

namespace RimChronicles.Game.Video;

/// <summary>
/// Export for video (video plan V5): writes the colony's video package to
/// <c>RimChronicles/video/&lt;colony-id&gt;-day&lt;N&gt;/</c> in the save data folder: the story file, the player's
/// README, the AI's brief, the hosting terms, a blank submission, the shot-list schema, a starter shot list (V7) and the
/// finished cards (V6). The game's facts are read
/// here on the main thread; the files are built and written on the chronicle's writer.
/// </summary>
public static class VideoExport
{
    /// <summary>Email attachments over this size often bounce (most providers cap them at about 25 MB).</summary>
    public const int MaxZipMb = 20;

    public static string Root => Path.Combine(GenFilePaths.SaveDataFolderPath, "RimChronicles", "video");

    /// <summary>Writes the package. With <paramref name="submission"/> (from the Send to RCN dialog, V11), it also fills
    /// in <c>submission.json</c> and zips the package beside its folder, ready to email.</summary>
    public static void Run(RimChroniclesGameComponent component, JsonObject? submission = null)
    {
        ChronicleDriver.Daily(component); // today's news in too; repeats nothing
        var log = component.Chronicle;
        if (!log.Started)
        {
            Messages.Message("Rim Chronicles: there's no chronicle yet. Try again tomorrow.", MessageTypeDefOf.RejectInput, historical: false);
            return;
        }

        var context = Context(component);
        var folder = Path.Combine(Root, $"{log.ColonyId}-day{GenDate.DaysPassed}");
        var chronicle = ChronicleFiles.LogOf(log.ColonyId);
        var videoRoot = RimChroniclesMod.VideoRoot ?? "";
        var schema = Path.Combine(SchemaFolder(), "manifest.schema.json");
        var main = component.MainThread;

        ChronicleFiles.Do(() =>
        {
            string message;
            try
            {
                Directory.CreateDirectory(folder);
                var export = ChronicleExport.Build(File.Exists(chronicle) ? File.ReadAllLines(chronicle) : [], context);
                var fonts = Path.Combine(videoRoot, "Cards", "fonts");
                var kit = new PackageKit
                {
                    ReadVideo = rel => File.Exists(Path.Combine(videoRoot, rel)) ? File.ReadAllText(Path.Combine(videoRoot, rel)) : null,
                    Schema = File.Exists(schema) ? File.ReadAllText(schema) : null,
                    Fonts = Directory.Exists(fonts)
                        ? Directory.GetFiles(fonts, "*.woff2").ToDictionary(f => Path.GetFileName(f), f => Convert.ToBase64String(File.ReadAllBytes(f)))
                        : new Dictionary<string, string>(),
                };
                Directory.CreateDirectory(Path.Combine(folder, "cards"));
                foreach (var (path, text) in VideoPackage.Files(export, kit))
                {
                    File.WriteAllText(Path.Combine(folder, path), text);
                }

                message = $"Rim Chronicles: video package written to {folder}";
                if (submission is not null)
                {
                    File.WriteAllText(Path.Combine(folder, "submission.json"), submission.ToJsonString(ChronicleExport.Indented));
                    var zip = folder + ".zip";
                    File.Delete(zip);
                    System.IO.Compression.ZipFile.CreateFromDirectory(folder, zip);
                    var mb = new FileInfo(zip).Length / 1048576.0;
                    message = mb > MaxZipMb
                        ? $"Rim Chronicles: the package is zipped ({mb:0.0} MB), but that's over {MaxZipMb} MB for email: {zip}"
                        : $"Rim Chronicles: ready to send. Email {zip} ({mb:0.0} MB) to the address on the mod's Workshop page.";
                }
            }
            catch (Exception ex)
            {
                message = $"Rim Chronicles: the video package couldn't be written ({ex.Message}).";
            }

            main.Post(() =>
            {
                Messages.Message(message, MessageTypeDefOf.NeutralEvent, historical: false);
                Log.Message($"[Rim Chronicles] {message}");
            });
        });
    }

    /// <summary>The game's side of the export: the ending, dates, reporter and sealed books.</summary>
    public static ExportContext Context(RimChroniclesGameComponent component)
    {
        var book = component.Endings;
        var current = book.Sealed;
        var today = GenDate.DaysPassed;
        var desk = component.Desk;
        JsonObject Sealed(GameEnd e) => SealedFile.Build(e, GameDates.Of(e.Day), e.Meaning, e.Roster, e.Memorial);
        var startDay = component.Chronicle.StartedTick >= 0 ? component.Chronicle.StartedTick / GenDate.TicksPerDay : 0;
        return new ExportContext
        {
            Colony = Faction.OfPlayer.Name,
            ColonyId = component.Chronicle.ColonyId,
            Card = current?.Card ?? VideoEndings.StorySoFar,
            CardTitle = current?.CardTitle ?? VideoEndings.Get(VideoEndings.StorySoFar).Title,
            Dev = current?.Dev ?? false,
            Founded = (startDay, GameDates.Of(startDay)),
            Ended = current is null ? null : (current.Day, GameDates.Of(current.Day)),
            Exported = (today, GameDates.Of(today)),
            ReporterPawn = component.ReporterPawn is { } r ? EndingRecorder.PawnId(r) : "",
            ReporterName = desk.Reporter.Name,
            ReporterPronoun = component.ReporterPawn is { } rp ? Plots.NemesisTracker.Pronoun(rp) : "she",
            Outlet = desk.Reporter.Outlet,
            Books = book.Book,
            RosterFinal = current?.Roster.Count ?? PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Count,
            ModVersion = typeof(VideoExport).Assembly.GetName().Version?.ToString() ?? "",
            Sealed = current is null ? null : Sealed(current),
            EarlierBooks = book.Ends.Where(e => e.Book < book.Book).Select(Sealed).ToList(),
            AfterwordFromTick = current?.Tick ?? -1,
        };
    }

    /// <summary>The shot-list schema: shipped in Video/schemas, or in the repository's docs when run from a checkout.</summary>
    private static string SchemaFolder()
    {
        var shipped = Path.Combine(RimChroniclesMod.VideoRoot ?? "", "schemas");
        return Directory.Exists(shipped) ? shipped : Path.Combine(RimChroniclesMod.RootDir ?? "", "docs", "SPEC-video-feature", "schemas");
    }

    [DebugAction("Rim Chronicles", "Video: export for video", allowedGameStates = AllowedGameStates.Playing)]
    public static void DevExport()
    {
        if (RimChroniclesGameComponent.Current is { } component)
        {
            Run(component);
        }
    }
}
