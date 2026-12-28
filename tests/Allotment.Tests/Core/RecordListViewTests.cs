namespace Allotment.Tests.Core;

/// <summary>
/// What the pool's Records tab lists, and what it asks the records for.
/// </summary>
public class RecordListViewTests
{
    private static readonly Month _january = new(2027, 1);

    [Fact]
    public void AViewOfAMonth_AsksForThatMonthsRecords_AndForNothingElse()
    {
        var view = new RecordListView { Month = _january };

        view.Filter.Should().Be(new RecordFilter { Month = _january });
        view.IsSearching.Should().BeFalse();
        view.IsNarrowed.Should().BeFalse();
        view.ShowsYears.Should().BeFalse();
    }

    [Fact]
    public void EveryMonth_AndWhatIsNotExplained_AskForNoMonth_AndShowTheYears()
    {
        var all = new RecordListView { Month = _january, Shown = RecordsShown.All };
        var unexplained = all with { Shown = RecordsShown.Unexplained };

        all.Filter.Should().Be(new RecordFilter());
        all.ShowsYears.Should().BeTrue();
        unexplained.Filter.Should().Be(new RecordFilter { IsUnexplained = true });
        unexplained.ShowsYears.Should().BeTrue();
    }

    [Fact]
    public void ASearch_IsAskedForTrimmed_AndOnlyWhereItSearchesForSomething()
    {
        var view = new RecordListView { Month = _january };

        (view with { Search = "  grocer " }).Filter.Search.Should().Be("grocer");
        (view with { Search = "  grocer " }).IsNarrowed.Should().BeTrue();
        (view with { Search = "   " }).Filter.Search.Should().BeNull();
        (view with { Search = "   " }).IsNarrowed.Should().BeFalse();
    }

    [Fact]
    public void OneWayOfTheMoney_AndAPlot_NarrowTheList()
    {
        var view = new RecordListView { Month = _january };

        (view with { Direction = RecordDirection.Out }).IsNarrowed.Should().BeTrue();
        (view with { Direction = RecordDirection.Out }).Filter.Direction.Should().Be(RecordDirection.Out);
        (view with { PlotId = 12 }).IsNarrowed.Should().BeTrue();
        (view with { PlotId = 12 }).Filter.PlotId.Should().Be(12);
    }

    [Fact]
    public void AnotherMonth_IsListedByMonth_WithTheSearchAndThePlotAsTheyAre()
    {
        var view = new RecordListView { Month = _january, Shown = RecordsShown.Unexplained, Direction = RecordDirection.In, Search = "grocer", PlotId = 12 };

        view.OfMonth(_january.AddMonths(1)).Should().Be(view with { Month = new Month(2027, 2), Shown = RecordsShown.Month });
    }

    [Fact]
    public void WhatALinkAskedFor_StandsInTheBoxTrimmed_AmongTheRecordsOfEveryMonth()
    {
        var view = new RecordListView { Month = _january, Direction = RecordDirection.Out };

        view.Asked(" plot:food ", null).Should().Be(view with { Shown = RecordsShown.All, Search = "plot:food" });
        view.Asked(null, 12).Should().Be(view with { Shown = RecordsShown.All, PlotId = 12 });
        (view with { Search = "grocer", PlotId = 3 }).Asked(null, 12).Should().Be(view with { Shown = RecordsShown.All, PlotId = 12 });
    }

    [Fact]
    public void AnAccountsRecords_AreOfEveryMonthAndEveryPlot_WithTheSearchThatSaysWhich()
    {
        var view = new RecordListView { Month = _january, Search = "grocer", PlotId = 12 };

        view.OfAccount("Credit Card").Should().Be(view with { Shown = RecordsShown.All, Search = "account:credit-card", PlotId = null });
    }

    [Fact]
    public void AStatementThatWasRead_IsShownInTheMonthOfItsLastRow_WithNoSearchAndNoPlot()
    {
        var view = new RecordListView { Month = _january, Shown = RecordsShown.All, Direction = RecordDirection.Out, Search = "grocer", PlotId = 12 };

        view.Imported(new DateOnly(2027, 3, 28)).Should().Be(new RecordListView { Month = new Month(2027, 3), Direction = RecordDirection.Out });
    }

    [Fact]
    public void TheSameViewAgain_IsEqual_SoTheListOnThePageIsStillTheOneWanted()
    {
        var view = new RecordListView { Month = _january, Search = "grocer" };

        (view with { Shown = RecordsShown.Month }).Should().Be(view);
        (view with { Search = "grocer " }).Should().NotBe(view);
    }
}