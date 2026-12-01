using RimChronicles.Core.News;
using RimChronicles.Core.Persistence;
using RimChronicles.Tests.TestSupport;

namespace RimChronicles.Tests.Core;

public class HostingTests
{
    private static NewsDesk Desk() => new() { Reporter = new ReporterState { Name = "Mira Voss", Outlet = "the Rim Dispatch", Persona = "dry, wry and slightly cynical" } };

    [Theory]
    [InlineData(HostingOutcome.Hosted, 2, 5, "glowing")]
    [InlineData(HostingOutcome.Failed, 2, -5, "does not spare")]
    [InlineData(HostingOutcome.Cancelled, 2, -5, "sent Mira Voss of the Rim Dispatch away")]
    [InlineData(HostingOutcome.Refused, 3, -10, "refused to host")]
    public void EachOutcome_HasItsEditorialVoiceAndGoodwill(HostingOutcome outcome, int bulletins, int goodwill, string editorial)
    {
        Assert.Equal(bulletins, Hosting.ToneBulletins(outcome));
        Assert.Equal(goodwill, Hosting.Goodwill(outcome));
        Assert.Contains(editorial, Hosting.Editorial(outcome, "Mira Voss", "the Rim Dispatch", "Wyrmfold", "she"));
    }

    [Fact]
    public void TheEnding_SetsTheNextBulletinsVoice_AndClosesTheReport()
    {
        var desk = Desk();
        desk.Offered(40, 7, "Wyrmfold");
        Assert.Equal(7, desk.HostingQuestId);
        Assert.NotNull(desk.CurrentReport);

        var report = desk.HostingEnded(HostingOutcome.Refused, 42, "Wyrmfold", "she");
        Assert.Equal(HostingOutcome.Refused, report!.Outcome);
        Assert.Equal(42, report.EndDay);
        Assert.Equal(-1, desk.HostingQuestId);
        Assert.Null(desk.CurrentReport);
        Assert.Equal(3, desk.Reporter.ColdBulletinsLeft);
        Assert.Contains("hostile to Wyrmfold", desk.Reporter.CurrentPersona);

        Assert.Null(desk.HostingEnded(HostingOutcome.Hosted, 43, "Wyrmfold", "she")); // once only
    }

    [Fact]
    public void AGlowingReview_KeepsTheReportersOwnVoice_Warmed()
    {
        var desk = Desk();
        desk.Offered(40, 7, "Wyrmfold");
        desk.HostingEnded(HostingOutcome.Hosted, 43, "Wyrmfold", "she");
        Assert.StartsWith("dry, wry and slightly cynical", desk.Reporter.CurrentPersona);
        Assert.Contains("warm about Wyrmfold", desk.Reporter.CurrentPersona);
    }

    [Fact]
    public void AVoidVisit_LeavesTheVoiceAlone()
    {
        var desk = Desk();
        desk.Offered(40, 7, "Wyrmfold");
        desk.HostingEnded(HostingOutcome.Void, 41, "Wyrmfold", "she");
        Assert.Equal(0, desk.Reporter.ColdBulletinsLeft);
    }

    [Fact]
    public void FieldReports_SaveAndLoad_AndAnOldSaveHasNone()
    {
        var desk = Desk();
        var report = desk.Offered(40, 7, "Wyrmfold");
        report.Moments.Add("Day 41: a raid hit the colony while she was there");
        var saving = new DictionaryArchive(ArchiveMode.Saving);
        desk.Expose(saving);

        var loaded = new NewsDesk();
        loaded.Expose(new DictionaryArchive(ArchiveMode.Loading, saving.Data));
        Assert.Equal(7, loaded.HostingQuestId);
        Assert.Equal(report.Moments, loaded.CurrentReport!.Moments);

        var old = new NewsDesk();
        old.Expose(new DictionaryArchive(ArchiveMode.Loading));
        Assert.Empty(old.FieldReports);
        Assert.Equal(-1, old.HostingQuestId);
    }

    [Fact]
    public void TheOffer_StatesTheTerms()
    {
        var text = Hosting.OfferText("Mira Voss", "the Rim Dispatch", "Wyrmfold", "she");
        Assert.Contains("2 days", text);
        Assert.Contains("glowing review", text);
        Assert.Contains("negative", text);
        Assert.Contains("hostile", text);
    }
}
