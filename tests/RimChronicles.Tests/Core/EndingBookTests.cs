using RimChronicles.Core.Persistence;
using RimChronicles.Core.Video;
using RimChronicles.Tests.TestSupport;

namespace RimChronicles.Tests.Core;

public class EndingBookTests
{
    private static FateRecord Lost(string pawn, int tick, Fate fate = Fate.Killed, Culprit by = Culprit.Faction, string faction = "faction-3") =>
        new() { Pawn = pawn, Tick = tick, Fate = fate, By = by, Faction = faction };

    [Fact]
    public void Ledger_KeepsOneRecordPerPawn_TheLatest()
    {
        var ledger = new FateLedger();
        ledger.Add(Lost("pawn-1", 100, Fate.Kidnapped));
        ledger.Add(Lost("pawn-1", 200, Fate.Killed));
        Assert.Single(ledger.Records);
        Assert.Equal(Fate.Killed, ledger.Records[0].Fate);
    }

    [Fact]
    public void Ledger_KeepsAtMostMaxKept()
    {
        var ledger = new FateLedger();
        for (var i = 0; i < FateLedger.MaxKept + 5; i++)
        {
            ledger.Add(Lost($"pawn-{i}", i));
        }

        Assert.Equal(FateLedger.MaxKept, ledger.Records.Count);
        Assert.Equal("pawn-5", ledger.Records[0].Pawn);
    }

    [Fact]
    public void Ledger_Last_IsTheLastDaysOfStillLostPawns_OldestFirst()
    {
        var ledger = new FateLedger();
        ledger.Add(Lost("pawn-old", 0));
        ledger.Add(Lost("pawn-b", 1_000_000));
        ledger.Add(Lost("pawn-back", 1_050_000)); // rescued since: not lost
        ledger.Add(Lost("pawn-a", 900_000));

        var last = ledger.Last(p => p != "pawn-back");
        Assert.Equal(["pawn-a", "pawn-b"], last.Select(f => f.Pawn));
    }

    [Fact]
    public void Ledger_Last_Empty() => Assert.Empty(new FateLedger().Last(_ => true));

    [Fact]
    public void Ledger_Forget()
    {
        var ledger = new FateLedger();
        ledger.Add(Lost("pawn-1", 1));
        ledger.Forget("pawn-1");
        Assert.Empty(ledger.Records);
    }

    [Fact]
    public void GameEnd_ForFall_FillsTheCardAndSlots()
    {
        var end = GameEnd.ForFall([Lost("pawn-1", 1, by: Culprit.Empire, faction: "faction-7"), Lost("pawn-2", 2, Fate.Died, Culprit.None, "")], null, null);
        Assert.Equal(VideoEndings.FallenEmpire, end.Card);
        Assert.Equal("faction-7", end.Faction);
        Assert.Equal(["pawn-1", "pawn-2"], end.LastPawns);
        Assert.Equal(2, end.Fates.Count);
        Assert.Equal("", end.Cause);
    }

    [Fact]
    public void GameEnd_ForFall_Rim_WritesTheCauseInLowerCase()
    {
        var end = GameEnd.ForFall([new FateRecord { Pawn = "pawn-1", Fate = Fate.Died, Cause = RimCause.Hunger }], null, null);
        Assert.Equal(VideoEndings.FallenRim, end.Card);
        Assert.Equal("hunger", end.Cause);
    }

    [Fact]
    public void GameEnd_DevTitle_AndDescribe()
    {
        var end = new GameEnd { Card = VideoEndings.IndependenceWar, Dev = true, Rival = "choir", Survivor = "empire", Day = 300 };
        Assert.Equal("Independence (dev)", end.CardTitle);
        Assert.Equal("independence-war (dev); book 1; day 300; rival choir; survivor empire", end.Describe());
    }

    [Fact]
    public void Book_TheFirstEndingSeals_LaterOnesAreAfterword()
    {
        var book = new EndingBook();
        Assert.Null(book.Sealed);
        Assert.True(book.Record(new GameEnd { Card = VideoEndings.Imperial }));
        Assert.False(book.Record(new GameEnd { Card = VideoEndings.ShipLaunch }));
        Assert.Equal(VideoEndings.Imperial, book.Sealed!.Card);
        Assert.False(book.Fell);
        Assert.False(book.NewBook()); // only a fall opens a new book
    }

    [Fact]
    public void Book_RejectsUnknownCardsAndTheStorySoFar()
    {
        var book = new EndingBook();
        Assert.False(book.Record(new GameEnd { Card = "fallen-moon" }));
        Assert.False(book.Record(new GameEnd { Card = VideoEndings.StorySoFar }));
        Assert.Empty(book.Ends);
    }

    [Fact]
    public void Book_AfterAFall_NewWanderersOpenBookTwo()
    {
        var book = new EndingBook();
        book.Fates.Add(Lost("pawn-1", 1));
        Assert.True(book.Record(new GameEnd { Card = VideoEndings.FallenRaid }));
        Assert.True(book.Fell);

        Assert.True(book.NewBook());
        Assert.Equal(2, book.Book);
        Assert.Null(book.Sealed);
        Assert.Empty(book.Fates.Records);
        Assert.True(book.Record(new GameEnd { Card = VideoEndings.ShipLaunch }));
        Assert.Equal(2, book.Sealed!.Book);
        Assert.Equal(1, book.Ends[0].Book);
    }

    [Fact]
    public void Book_RoundTripsThroughTheArchive_WithFates()
    {
        var book = new EndingBook();
        book.Fates.Add(Lost("pawn-9", 5, Fate.Kidnapped));
        book.Record(new GameEnd
        {
            Card = VideoEndings.FallenNemesis, Nemesis = "pawn-66", PowersStanding = ["empire"], LastPawns = ["pawn-1"],
            Fates = [new FateRecord { Pawn = "pawn-1", Fate = Fate.Killed, By = Culprit.Faction, ByNemesis = true, Nemesis = "pawn-66" }],
        });
        book.NewBook();

        var saving = new DictionaryArchive(ArchiveMode.Saving);
        book.Expose(saving);
        var loaded = new EndingBook();
        loaded.Expose(new DictionaryArchive(ArchiveMode.Loading, saving.Data));

        Assert.Equal(2, loaded.Book);
        var end = Assert.Single(loaded.Ends);
        Assert.Equal(VideoEndings.FallenNemesis, end.Card);
        Assert.Equal(["empire"], end.PowersStanding);
        Assert.True(Assert.Single(end.Fates).ByNemesis);
        Assert.Empty(loaded.Fates.Records); // cleared by the new book
    }

    [Fact]
    public void Book_LoadsFromNothing()
    {
        var loaded = new EndingBook();
        loaded.Expose(new DictionaryArchive(ArchiveMode.Loading, new Dictionary<string, object?>()));
        Assert.Equal(1, loaded.Book);
        Assert.Empty(loaded.Ends);
        Assert.NotNull(loaded.Fates);
    }
}
