using RimChronicles.Core.Powers;
using Xunit;

namespace RimChronicles.Tests.Core;

public class LiberationTests
{
    private static readonly Dictionary<Power, string> Names = new() { [Power.Empire] = "Empire of Caa", [Power.Choir] = "The Hollow Choir" };

    [Fact]
    public void AnAlly_FreesOnlyWhatItsSideLostToTheRival()
    {
        Assert.True(Liberations.Eligible(Power.Empire.Id, Power.Choir, "Empire of Caa", Names, formerHostile: true));
        Assert.False(Liberations.Eligible(Power.Empire.Id, Power.Choir, "Pact of Caorbium", Names, formerHostile: false)); // not the ally's
        Assert.False(Liberations.Eligible(Power.Empire.Id, Power.Empire, "Pact of Caorbium", Names, formerHostile: false)); // the ally's own conquest
        Assert.True(Liberations.Eligible(Power.Choir.Id, Power.Empire, "The Hollow Choir", Names, formerHostile: true));
    }

    [Fact]
    public void AnIndependent_FreesWhatEitherPowerTookFromAFriendlyOrNeutralFaction()
    {
        Assert.True(Liberations.Eligible(Side.Independent, Power.Empire, "Pact of Caorbium", Names, formerHostile: false));
        Assert.True(Liberations.Eligible(Side.Independent, Power.Choir, "Pact of Caorbium", Names, formerHostile: false));
        Assert.False(Liberations.Eligible(Side.Independent, Power.Empire, "Garbage Pillers", Names, formerHostile: true));
        Assert.False(Liberations.Eligible(Side.Independent, Power.Choir, "Empire of Caa", Names, formerHostile: true)); // a power's loss
    }

    [Fact]
    public void AnUndeclaredColony_GetsNoQuests_AndNoCredit()
    {
        Assert.False(Liberations.Eligible(Side.Undeclared, Power.Empire, "Pact of Caorbium", Names, formerHostile: false));
        Assert.Null(Liberations.CreditFor(Side.Undeclared, Power.Empire, warStarted: true));
    }

    [Fact]
    public void Results_CountOnTheFrontInTheWar_AndAsJobsBeforeIt()
    {
        Assert.True(Liberations.CreditFor(Power.Empire.Id, Power.Choir, warStarted: true)!.Front);
        Assert.True(Liberations.CreditFor(Side.Independent, Power.Choir, warStarted: true)!.Front);
        Assert.Same(Power.Empire, Liberations.CreditFor(Power.Empire.Id, Power.Choir, warStarted: false)!.Plot); // the ally's plot
        Assert.Same(Power.Choir, Liberations.CreditFor(Side.Independent, Power.Choir, warStarted: false)!.Plot); // against the holder
    }

    [Fact]
    public void ATown_IsQueuedOnce_WhileItsLiberationIsOpen()
    {
        var book = new Liberations();
        Assert.True(book.Queue(10, "Ludeon", Power.Choir, "Empire of Caa"));
        Assert.False(book.Queue(11, "Ludeon", Power.Choir, "Empire of Caa"));
        Assert.True(book.Queue(9, "Frijole", Power.Choir, "Empire of Caa"));
        Assert.Equal(["Frijole", "Ludeon"], book.Waiting.Select(e => e.Settlement));

        book.Entries[0].State = LiberationState.Success;
        Assert.True(book.Queue(30, "Ludeon", Power.Choir, "Empire of Caa")); // taken again later: a new liberation
    }

    [Fact]
    public void Prune_KeepsTheOpenOnesAndTheNewestFinished()
    {
        var book = new Liberations();
        for (var i = 0; i < Liberations.MaxFinishedKept + 5; i++)
        {
            book.Queue(i, $"T{i}", Power.Empire, "X");
            book.Entries[^1].State = LiberationState.Lapsed;
        }

        book.Queue(99, "Open", Power.Empire, "X");
        book.Prune();
        Assert.Equal(Liberations.MaxFinishedKept + 1, book.Entries.Count);
        Assert.Equal("T5", book.Entries[0].Settlement);
        Assert.Contains(book.Entries, e => e.Settlement == "Open");
    }
}
