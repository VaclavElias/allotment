namespace Allotment.Tests.Core;

/// <summary>
/// The records' drawing of where a pool's money went (D60): the two sides differ by what the accounts hold
/// more or less, which is the last part of the smaller side, and the plots of pools the user has no access to
/// are one part with no name.
/// </summary>
public class RecordedFlowTests
{
    private const int Salary = 10;
    private const int Food = 20;
    private const int Bills = 21;
    private const int Holiday = 22;

    private static readonly Month _march = new(2027, 3);
    private static readonly Period _shown = Period.Of(_march);
    private static readonly Destination _lines = Destination.ToPool(1, PoolTab.Lines);
    private static readonly Destination _records = Destination.ToPool(1, PoolTab.Records);

    private static readonly PoolSummary _pool = new()
    {
        Id = 1,
        Name = "Everyday",
        Currency = "GBP",
        Colour = Colour.Leaf,
        StartsOn = new Month(2026, 1),
        Role = PoolRole.Owner,
        Plots = [Plot(Food, "Food"), Plot(Bills, "Bills"), Plot(Holiday, "Holiday")]
    };

    [Fact]
    public void WhatCameIn_WentToThePlots_AndTheRestStayedInTheAccounts()
    {
        // The holiday plot got 40 back beyond what went out of it, and 500 were moved to savings.
        var sums = new RecordedSums([new(Salary, 2400m)], 50m, [new(Food, 300m), new(Bills, 900m), new(Holiday, -40m)], 60m, 10m, 25m, 0m, 500m, 14, 2);

        var flow = RecordedFlow.Of(_pool, Recorded(sums), _shown);

        flow.ComesIn.Should().Equal(
            new FlowPart("line-Salary", "Salary", 2400m, FlowKind.Line, Colour.Leaf, _lines),
            new FlowPart("other-income", "Other income", 50m, FlowKind.Line, Colour.Leaf, _records),
            new FlowPart("plot-22", "Back into Holiday", 40m, FlowKind.Plot, null, Destination.ToPlot(Holiday)),
            new FlowPart("unexplained", "Not explained", 10m, FlowKind.Unexplained, LeadsTo: _records));
        flow.GoesTo.Should().Equal(
            new FlowPart("plot-20", "Food", 300m, FlowKind.Plot, null, Destination.ToPlot(Food)),
            new FlowPart("plot-21", "Bills", 900m, FlowKind.Plot, null, Destination.ToPlot(Bills)),
            new FlowPart("no-plot", "Commitments with no plot", 60m, FlowKind.Line, Colour.Leaf, _lines),
            new FlowPart("unexplained", "Not explained", 25m, FlowKind.Unexplained, LeadsTo: _records),
            new FlowPart("transfers", "To other accounts", 500m, FlowKind.Plain),
            new FlowPart("kept", "Stayed in the accounts", 715m, FlowKind.Plain));
        flow.Summary.Should().Be("2,500.00 GBP came in and 1,285.00 GBP went out, by 14 records. Transfers took 500.00 GBP to other accounts. The accounts hold 715.00 GBP more than at the start of the month. Not explained yet: 2 records.");
        ShouldBalance(flow);
    }

    [Fact]
    public void WhatWentOutBeyondWhatCameIn_CameFromWhatTheAccountsHeld()
    {
        var sums = new RecordedSums([new(Salary, 1000m)], 0m, [new(Food, 300m), new(Bills, 900m)], 0m, 0m, 0m, 150m, 0m, 9, 0);

        var flow = RecordedFlow.Of(_pool, Recorded(sums), Period.OfYear(2027));

        flow.ComesIn.Select(part => (part.Key, part.Name, part.Amount)).Should().Equal(
            ("line-Salary", "Salary", 1000m),
            ("transfers", "From other accounts", 150m),
            ("kept", "From what the accounts held", 50m));
        flow.GoesTo.Select(part => (part.Key, part.Amount)).Should().Equal(("plot-20", 300m), ("plot-21", 900m));
        flow.Summary.Should().Be("1,000.00 GBP came in and 1,200.00 GBP went out, by 9 records. Transfers brought 150.00 GBP from other accounts. The accounts hold 50.00 GBP less than at the start of the year.");
        ShouldBalance(flow);
    }

    [Fact]
    public void ThePlots_AreThePoolsOwnInItsOrder_ThenThoseOfOtherPools_AndAsOneThoseTheUserDoesNotSee()
    {
        var trips = new NamedPlot(40, 2, "Trips", "Together", Colour.Sky);
        var sums = new RecordedSums([new(Salary, 2000m)], 0m, [new(98, 70m), new(40, 120m), new(Bills, 900m), new(99, 30m), new(Food, 300m), new(97, -15m)], 0m, 0m, 0m, 0m, 0m, 20, 0);

        var flow = RecordedFlow.Of(_pool, Recorded(sums, trips), _shown);

        flow.GoesTo.Should().Equal(
            new FlowPart("plot-20", "Food", 300m, FlowKind.Plot, null, Destination.ToPlot(Food)),
            new FlowPart("plot-21", "Bills", 900m, FlowKind.Plot, null, Destination.ToPlot(Bills)),
            new FlowPart("plot-40", "Together: Trips", 120m, FlowKind.Plot, Colour.Sky, Destination.ToPlot(40)),
            new FlowPart("plot-hidden", "A plot of another pool", 100m, FlowKind.Plot),
            new FlowPart("kept", "Stayed in the accounts", 595m, FlowKind.Plain));
        flow.ComesIn.Should().Contain(new FlowPart("plot-hidden", "Back into a plot of another pool", 15m, FlowKind.Plot));
        ShouldBalance(flow);
    }

    [Fact]
    public void TwoIncomesOfOneName_AreOnePart_AndAnIncomeWhoseLineIsGoneIsStillAnIncome()
    {
        var sums = new RecordedSums([new(Salary, 1000m), new(11, 1400m), new(12, 80m)], 0m, [], 0m, 0m, 0m, 0m, 0m, 3, 0);
        var recorded = new PoolRecorded("GBP", [new(_march, sums)], new Dictionary<int, string> { [Salary] = "Salary", [11] = "Salary" }, [], _march, _march, new RatesInUse(ExchangeRates.None, null, []), []);

        var flow = RecordedFlow.Of(_pool, recorded, _shown);

        flow.ComesIn.Select(part => (part.Key, part.Amount)).Should().Equal(("line-Salary", 2400m), ("line-Income", 80m));
        flow.GoesTo.Should().Equal(new FlowPart("kept", "Stayed in the accounts", 2480m, FlowKind.Plain));
    }

    [Fact]
    public void AMonthWithNoRecord_IsEmpty_AndSaysSo()
    {
        var flow = RecordedFlow.Of(_pool, Recorded(RecordedSums.None), _shown);

        flow.IsEmpty.Should().BeTrue();
        flow.Summary.Should().Be("There is no record in March 2027.");
        RecordedFlow.Of(_pool, Recorded(RecordedSums.None), Period.OfYear(2026)).Summary.Should().Be("There is no record in 2026.");
    }

    [Fact]
    public void AMonthOfTransfersAlone_SaysThatNothingCameInAndNothingWentOut()
    {
        var sums = new RecordedSums([], 0m, [], 0m, 0m, 0m, 0m, 200m, 1, 0);

        var flow = RecordedFlow.Of(_pool, Recorded(sums), _shown);

        flow.ComesIn.Should().Equal(new FlowPart("kept", "From what the accounts held", 200m, FlowKind.Plain));
        flow.GoesTo.Should().Equal(new FlowPart("transfers", "To other accounts", 200m, FlowKind.Plain));
        flow.Summary.Should().Be("Nothing came in and nothing went out, by one record. Transfers took 200.00 GBP to other accounts. The accounts hold 200.00 GBP less than at the start of the month.");
    }

    [Fact]
    public void TransfersThatWentBothWays_HaveAFlowOfTheirOwn()
    {
        var sums = new RecordedSums([], 0m, [], 0m, 0m, 0m, 560m, 610m, 3, 0);

        var transfers = RecordedFlow.Transfers(_pool, Recorded(sums));

        transfers.Should().NotBeNull();
        transfers.ComesIn.Select(part => (part.Key, part.Amount)).Should().Equal(("transfers-in", 560m), ("kept", 50m));
        transfers.GoesTo.Select(part => (part.Key, part.Amount)).Should().Equal(("transfers-out", 610m));
        transfers.Summary.Should().Be("Transfers brought 560.00 GBP from other accounts and took 610.00 GBP to other accounts: neither income nor spending.");

        RecordedFlow.Transfers(_pool, Recorded(new RecordedSums([], 0m, [], 0m, 0m, 0m, 0m, 200m, 1, 0))).Should().BeNull("one way alone is drawn whole in the money's flow");
    }

    [Fact]
    public void TheMonthsToShow_RunFromTheFirstRecordToThisMonth_OrToARecordDatedAhead()
    {
        var first = new Month(2025, 11);
        var none = RecordedFlow.Range(null, _march);
        var past = RecordedFlow.Range(Recorded(RecordedSums.None) with { First = first, Last = new Month(2027, 1) }, _march);
        var ahead = RecordedFlow.Range(Recorded(RecordedSums.None) with { First = first, Last = new Month(2027, 5) }, _march);

        (none.First, none.Last).Should().Be((_march, _march));
        (past.First, past.Last, past.Now).Should().Be((first, _march, _march));
        (ahead.First, ahead.Last).Should().Be((first, new Month(2027, 5)));
    }

    [Fact]
    public void TheDrawingOpens_AtTheLastMonthThatHasARecord_AndNeverAhead()
    {
        RecordedFlow.Start(null, _march).Should().Be(_shown);
        RecordedFlow.Start(Recorded(RecordedSums.None) with { Last = new Month(2027, 1) }, _march).Should().Be(Period.Of(new Month(2027, 1)));
        RecordedFlow.Start(Recorded(RecordedSums.None) with { Last = new Month(2027, 5) }, _march).Should().Be(_shown);
    }

    // The two sides of a drawing hold the same amount, with what the accounts kept or gave.
    private static void ShouldBalance(Flow flow) => flow.ComesIn.Sum(part => part.Amount).Should().Be(flow.GoesTo.Sum(part => part.Amount));

    // The records of one month, with the salary's name and the plots of other pools the user sees.
    private static PoolRecorded Recorded(RecordedSums sums, params NamedPlot[] otherPlots) =>
        new("GBP", [new(_march, sums)], new Dictionary<int, string> { [Salary] = "Salary" }, otherPlots, _march, _march, new RatesInUse(ExchangeRates.None, null, []), []);

    private static PlotSummary Plot(int id, string name) => new() { Id = id, PoolId = 1, Name = name, StartsOn = new Month(2026, 1), PoolName = "Everyday", Currency = "GBP" };
}