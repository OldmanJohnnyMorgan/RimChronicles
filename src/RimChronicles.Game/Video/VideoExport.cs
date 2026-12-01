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
    public const string RepoUrl = "https://github.com/OldmanJohnnyMorgan/RimChronicles";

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
        var schemaDir = SchemaFolder();
        var slots = new Dictionary<string, string>
        {
            ["colony"] = context.Colony, ["card"] = context.Card, ["card_title"] = context.CardTitle,
            ["founded_day"] = context.Founded.Day.ToString(), ["last_day"] = (context.Ended?.Day ?? context.Exported.Day).ToString(),
            ["reporter"] = context.ReporterName, ["outlet"] = context.Outlet, ["repo"] = RepoUrl,
        };
        var main = component.MainThread;

        ChronicleFiles.Do(() =>
        {
            string message;
            try
            {
                Directory.CreateDirectory(folder);
                var export = ChronicleExport.Build(File.Exists(chronicle) ? File.ReadAllLines(chronicle) : [], context);
                File.WriteAllText(Path.Combine(folder, "chronicle-export.json"), export.ToJsonString(ChronicleExport.Indented));
                foreach (var name in new[] { "README.txt", "BRIEF.md", "TERMS.txt" })
                {
                    var source = Path.Combine(videoRoot, name);
                    if (File.Exists(source))
                    {
                        File.WriteAllText(Path.Combine(folder, name), Fill(File.ReadAllText(source), slots));
                    }
                }

                var schema = Path.Combine(schemaDir, "manifest.schema.json");
                if (File.Exists(schema))
                {
                    File.Copy(schema, Path.Combine(folder, "manifest.schema.json"), overwrite: true);
                }

                File.WriteAllText(Path.Combine(folder, "submission.json"), BlankSubmission().ToJsonString(ChronicleExport.Indented));
                File.WriteAllText(Path.Combine(folder, "manifest.json"), StarterManifest.Build(export).ToJsonString(ChronicleExport.Indented));
                var cardsDir = Path.Combine(videoRoot, "Cards");
                var kit = new CardKit
                {
                    Read = rel => File.Exists(Path.Combine(cardsDir, rel)) ? File.ReadAllText(Path.Combine(cardsDir, rel)) : null,
                    Fonts = Directory.Exists(Path.Combine(cardsDir, "fonts"))
                        ? Directory.GetFiles(Path.Combine(cardsDir, "fonts"), "*.woff2").ToDictionary(f => Path.GetFileName(f), f => Convert.ToBase64String(File.ReadAllBytes(f)))
                        : new Dictionary<string, string>(),
                };
                var cards = Path.Combine(folder, "cards");
                Directory.CreateDirectory(cards);
                foreach (var (name, svg) in CardWriter.All(export, kit))
                {
                    File.WriteAllText(Path.Combine(cards, name), svg);
                }

                var ofl = Path.Combine(cardsDir, "fonts", "OFL.txt");
                if (File.Exists(ofl))
                {
                    File.Copy(ofl, Path.Combine(cards, "FONTS-OFL.txt"), overwrite: true);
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

    public static string Fill(string template, IReadOnlyDictionary<string, string> slots)
    {
        foreach (var (key, value) in slots)
        {
            template = template.Replace("{{" + key + "}}", value, StringComparison.Ordinal);
        }

        return template;
    }

    private static JsonObject BlankSubmission() => new()
    {
        ["submission_version"] = 1,
        ["terms"] = "TERMS.txt, consent version 1",
        ["credit"] = new JsonObject { ["name"] = "Anonymous", ["channel"] = "" },
        ["reply_to"] = "",
        ["notes"] = "",
        ["consent"] = new JsonObject { ["consent_version"] = 1, ["agree_terms"] = false, ["age_ok"] = false, ["own_game"] = false },
    };

    [DebugAction("Rim Chronicles", "Video: export for video", allowedGameStates = AllowedGameStates.Playing)]
    public static void DevExport()
    {
        if (RimChroniclesGameComponent.Current is { } component)
        {
            Run(component);
        }
    }
}
