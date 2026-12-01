using System.Collections.Concurrent;
using Verse;

namespace RimChronicles.Game.Video;

/// <summary>
/// The chronicle's file work, on one background writer (video plan V4, spec rev. 7 §3.4): logging never stalls the game.
/// The main thread builds every line; this only appends, trims after a reload, and writes whole files, in the order
/// asked. It touches no game state (rule 4). Failures are logged once from the main thread's next frame.
/// </summary>
public static class ChronicleFiles
{
    private static readonly BlockingCollection<Action> Work = new();
    private static readonly object StartLock = new();
    private static Thread? _thread;

    /// <summary>A failure to report on the main thread (the writer can't call the game's log safely).</summary>
    private static volatile string? _failure;

    public static string Root => Path.Combine(GenFilePaths.SaveDataFolderPath, "RimChronicles", "chronicle");

    public static string FolderOf(string colonyId) => Path.Combine(Root, colonyId);

    public static string LogOf(string colonyId) => Path.Combine(FolderOf(colonyId), "chronicle.jsonl");

    public static void Append(string path, IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
        {
            return;
        }

        var copy = lines.ToArray();
        Enqueue(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllLines(path, copy);
        });
    }

    /// <summary>Runs <paramref name="work"/> on the writer, after everything asked before it. File work and plain data only.</summary>
    public static void Do(Action work) => Enqueue(work);

    /// <summary>Writes a whole file (sealed.json, the export).</summary>
    public static void Write(string path, string text) => Enqueue(() =>
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    });

    /// <summary>After a load: moves every entry past <paramref name="tick"/> to <c>abandoned/</c> (spec rev. 7 §3.5).</summary>
    public static void Trim(string colonyId, int tick, string stamp) => Enqueue(() =>
    {
        var path = LogOf(colonyId);
        if (!File.Exists(path))
        {
            return;
        }

        var lines = File.ReadAllLines(path);
        var (keep, cut) = Core.Video.ChronicleLog.SplitAt(lines, tick);
        if (cut.Count == 0)
        {
            return;
        }

        var abandoned = Path.Combine(FolderOf(colonyId), "abandoned");
        Directory.CreateDirectory(abandoned);
        File.WriteAllLines(Path.Combine(abandoned, $"{stamp}.jsonl"), cut);
        File.WriteAllLines(path + ".tmp", keep);
        File.Move(path + ".tmp", path, overwrite: true);
    });

    /// <summary>Waits until everything asked so far is written (tests, Dev Mode export). Main thread: keep it short.</summary>
    public static void Flush(TimeSpan timeout)
    {
        using var done = new ManualResetEventSlim();
        Enqueue(done.Set);
        done.Wait(timeout);
    }

    /// <summary>Called each frame from the main thread: logs a writer failure once.</summary>
    public static void ReportFailures()
    {
        if (_failure is { } failure)
        {
            _failure = null;
            Log.ErrorOnce($"[Rim Chronicles] Writing the chronicle failed; it may be missing entries. {failure}", "RimChronicles.ChronicleFiles".GetHashCode());
        }
    }

    private static void Enqueue(Action work)
    {
        EnsureThread();
        Work.Add(work);
    }

    private static void EnsureThread()
    {
        if (_thread is not null)
        {
            return;
        }

        lock (StartLock)
        {
            if (_thread is not null)
            {
                return;
            }

            _thread = new Thread(Run) { IsBackground = true, Name = "Rim Chronicles chronicle writer" };
            _thread.Start();
        }
    }

    private static void Run()
    {
        foreach (var work in Work.GetConsumingEnumerable())
        {
            try
            {
                work();
            }
            catch (Exception ex)
            {
                _failure = ex.ToString();
            }
        }
    }
}
