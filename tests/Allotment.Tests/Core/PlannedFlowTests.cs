namespace Allotment.Tests.Core;

/// <summary>
/// The plan's drawing of where a pool's money goes (D60): both sides hold the same amount, a part says where
/// it leads as a destination, and what belongs to a pool the user has no access to has no name.
/// </summary>
public class PlannedFlowTests
{
    private const int Salary = 10;
    private const int SalaryFromJune = 11;
    private const int Food = 20;
    private const int Bills = 21;
    private const int Holiday = 22;

    private static readonly Month _january = new(2027, 1);
    private static readonly Period _shown = Period.Of(_january);
    private static readonly NamedPool _together = new(2, "Together", "EUR", Colour.Pond);

    private static readonly PoolSummary _pool = new()
    {
        Id = 1,
        Name = "Everyday",
        Currency = "GBP",
        Colour = Colour.Leaf,
        StartsOn = _january,
        Role = PoolRole.Owner,
        Plots = [Plot(Food, "Food"), Plot(Bills, "Bills"), Plot(Holiday, "Holiday")]
    };

    private static readonly LineSummary[] _lines = [Income(Salary, "Salary"), Income(SalaryFromJune, "Salary")];

    [Fact]
    public void WhatComesIn_GoesToThePlots_AndTheRestIsNotAllotted()
    {
        var flow = FlowOf([Planned(_january, 2400m, 2000m, [(Food, 600m), (Bills, 1400m)])]);

        flow.ComesIn.Should().Equal(new FlowPart("line-Salary", "Salary", 2400m, FlowKind.Line, Colour.Leaf, Destination.ToPool(1, PoolTab.Lines)));
        flow.GoesTo.Should().Equal(
            new FlowPart("plot-20", "Food", 600m, FlowKind.Plot, null, Destination.ToPlot(Food)),
            new FlowPart("plot-21", "Bills", 1400m, FlowKind.Plot, null, Destination.ToPlot(Bills)),
            new FlowPart("remainder", "Not allotted", 400m, FlowKind.Plain));
        flow.Summary.Should().Be("2,400.00 GBP comes in, the pool allots 2,000.00 GBP and 400.00 GBP of the month is not allotted.");
        flow.IsEmpty.Should().BeFalse();
        flow.HasOther.Should().BeFalse();
        ShouldBalance(flow);
    }

    [Fact]
    public void WhatIsAllottedBeyondTheIncome_ComesFromWhatWasNotAllotted()
    {
        var flow = FlowOf([Planned(_january, 1000m, 1200m, [(Food, 400m), (Bills, 800m)])]);

        flow.ComesIn.Select(part => (part.Key, part.Name, part.Amount, part.Kind)).Should().Equal(
            ("line-Salary", "Salary", 1000m, FlowKind.Line),
            ("remainder", "From what was not allotted", 200m, FlowKind.Plain));
        flow.GoesTo.Select(part => part.Key).Should().Equal("plot-20", "plot-21");
        flow.Summary.Should().Be("1,000.00 GBP comes in, the pool allots 1,200.00 GBP and 200.00 GBP is taken from what was not allotted.");
        ShouldBalance(flow);
    }

    [Fact]
    public void AnIncomeChangedFromADate_IsTwoLinesOfOneName_AndOnePart()
    {
        var month = new Monthly<ProjectedPool>(_january, new ProjectedPool(1, 2400m, 0m, 2400m, [new(Salary, new DateOnly(2027, 1, 5), 1000m), new(SalaryFromJune, new DateOnly(2027, 1, 20), 1400m)], [], []));

        var flow = FlowOf([month]);

        flow.ComesIn.Should().ContainSingle().Which.Should().Be(new FlowPart("line-Salary", "Salary", 2400m, FlowKind.Line, Colour.Leaf, Destination.ToPool(1, PoolTab.Lines)));
        ShouldBalance(flow);
    }

    [Fact]
    public void WhatAnotherPoolGives_ComesIn_AndLeadsToThatPoolsDrawingOfTheSameMonth()
    {
        // The other pool takes 120 euros, which are 100 pounds in the plot.
        var given = new ProjectedAllotment(7, 2, Holiday, 1, 120m, 100m);
        var flow = FlowOf([Planned(_january, 2400m, 2200m, [(Food, 600m), (Bills, 1400m), (Holiday, 300m)], givenByOthers: [given])]);

        flow.ComesIn.Should().Equal(
            new FlowPart("line-Salary", "Salary", 2400m, FlowKind.Line, Colour.Leaf, Destination.ToPool(1, PoolTab.Lines)),
            new FlowPart("pool-2", "From Together", 100m, FlowKind.Pool, Colour.Pond, Destination.To(new PoolAddress(2, PoolTab.Flow) { Period = _shown }), new Money(120m, "EUR")));
        flow.GoesTo.Select(part => (part.Key, part.Amount)).Should().Equal(("plot-20", 600m), ("plot-21", 1400m), ("plot-22", 300m), ("remainder", 200m));
        flow.Summary.Should().Be("2,400.00 GBP comes in, other pools give 100.00 GBP, the pool allots 2,200.00 GBP and 200.00 GBP of the month is not allotted.");
        flow.HasOther.Should().BeTrue();
        ShouldBalance(flow);
    }

    [Fact]
    public void WhatAPoolTheUserDoesNotSeeGives_HasNoName_AndLeadsNowhere()
    {
        var given = new ProjectedAllotment(7, null, Holiday, 1, 100m, 100m);
        var flow = FlowOf([Planned(_january, 2400m, 2200m, [(Food, 600m), (Bills, 1400m), (Holiday, 300m)], givenByOthers: [given])]);

        flow.ComesIn[1].Should().Be(new FlowPart("pool-", "From another pool", 100m, FlowKind.Pool));
        ShouldBalance(flow);
    }

    [Fact]
    public void WhatThePoolGivesToAPlotOfAnotherPool_GoesToThatPlot_AndToNoNameWhereThePoolIsNotSeen()
    {
        var trips = new NamedPlot(40, 2, "Trips", "Together", Colour.Sky);
        RuleSummary[] rules = [new() { Id = 5, From = _pool.Named, Plot = trips, To = _together }, new() { Id = 6, From = _pool.Named }];

        // 150 pounds are 180 euros in the other pool's plot, and 50 go to a pool the user has no access to.
        ProjectedAllotment[] allotments = [new(5, 1, 40, 2, 150m, 180m), new(6, 1, null, null, 50m, 50m)];
        var flow = FlowOf([Planned(_january, 2400m, 2200m, [(Food, 600m), (Bills, 1400m)], allotments)], rules);

        flow.GoesTo.Should().Equal(
            new FlowPart("plot-20", "Food", 600m, FlowKind.Plot, null, Destination.ToPlot(Food)),
            new FlowPart("plot-21", "Bills", 1400m, FlowKind.Plot, null, Destination.ToPlot(Bills)),
            new FlowPart("plot-40", "Together: Trips", 150m, FlowKind.Plot, Colour.Sky, Destination.ToPlot(40), new Money(180m, "EUR")),
            new FlowPart("plot-", "A plot of another pool", 50m, FlowKind.Plot),
            new FlowPart("remainder", "Not allotted", 200m, FlowKind.Plain));
        ShouldBalance(flow);
    }

    [Fact]
    public void InAnotherCurrency_ThePartsSayOneAmount_AndALinkKeepsTheCurrency()
    {
        var given = new ProjectedAllotment(7, 2, Holiday, 1, 100m, 100m);
        var projection = new PoolProjection(_pool, [], new RatesInUse(ExchangeRates.None, null, [])) { OtherPools = [_together], Currency = "EUR" };

        var flow = PlannedFlow.Of(projection, [Planned(_january, 2400m, 2200m, [(Holiday, 300m)], givenByOthers: [given])], _lines, [], _shown);

        var fromTogether = flow.ComesIn.Single(part => part.Kind == FlowKind.Pool);

        fromTogether.Other.Should().BeNull("everything is in the one currency the pool is shown in");
        fromTogether.LeadsTo.Should().Be(Destination.To(new PoolAddress(2, PoolTab.Flow) { Period = _shown, In = "EUR" }));
        flow.Summary.Should().StartWith("2,400.00 EUR comes in");
    }

    [Fact]
    public void AYear_IsItsMonthsAddedUp_AndSaysWhichOfThemThePlanCovers()
    {
        var november = new Month(2027, 11);
        var year = Period.OfYear(2027);
        Monthly<ProjectedPool>[] months = [Planned(november, 2400m, 2000m, [(Food, 600m), (Bills, 1400m)]), Planned(november.AddMonths(1), 2400m, 2000m, [(Food, 600m), (Bills, 1400m)])];

        var flow = FlowOf(months, shown: year);

        flow.ComesIn.Should().ContainSingle().Which.Amount.Should().Be(4800m);
        flow.GoesTo.Select(part => part.Amount).Should().Equal(1200m, 2800m, 800m);
        flow.Summary.Should().Be("November 2027 to December 2027: 4,800.00 GBP comes in, the pool allots 4,000.00 GBP and 800.00 GBP of the year is not allotted.");
        FlowOf([months[1]], shown: year).Summary.Should().StartWith("December 2027 alone: 2,400.00 GBP comes in");
        ShouldBalance(flow);

        var whole = Enumerable.Range(0, 12).Select(index => Planned(_january.AddMonths(index), 100m, 100m, [(Food, 100m)])).ToList();

        FlowOf(whole, shown: year).Summary.Should().Be("1,200.00 GBP comes in, the pool allots 1,200.00 GBP and 0.00 GBP of the year is not allotted.");
    }

    [Fact]
    public void APeriodThePlanHasNoMonthOf_IsEmpty_AndSaysSo()
    {
        var flow = FlowOf([], shown: Period.OfYear(2031));

        flow.IsEmpty.Should().BeTrue();
        flow.Summary.Should().Be("The plan has no month in 2031.");
    }

    [Fact]
    public void AMonthInWhichNothingComesInAndNothingIsAllotted_HasNoPart()
    {
        var flow = FlowOf([Planned(_january, 0m, 0m, [])]);

        flow.IsEmpty.Should().BeTrue("a plot that is given nothing is not drawn");
        flow.Summary.Should().Be("0.00 GBP comes in, the pool allots 0.00 GBP and 0.00 GBP of the month is not allotted.");
    }

    // Both sides of a drawing hold the same amount: what comes in is what goes somewhere.
    private static void ShouldBalance(Flow flow) => flow.ComesIn.Sum(part => part.Amount).Should().Be(flow.GoesTo.Sum(part => part.Amount));

    private static Flow FlowOf(IReadOnlyList<Monthly<ProjectedPool>> months, IReadOnlyList<RuleSummary>? rules = null, Period? shown = null)
    {
        var projection = new PoolProjection(_pool, [], new RatesInUse(ExchangeRates.None, null, [])) { OtherPools = [_together] };

        return PlannedFlow.Of(projection, months, _lines, rules ?? [], shown ?? _shown);
    }

    // A month of the plan: the salary, what each plot receives, what the pool gives to plots of other pools
    // and what other pools give to its own.
    private static Monthly<ProjectedPool> Planned(Month month, decimal income, decimal allotted, (int PlotId, decimal Received)[] plots, ProjectedAllotment[]? givenToOthers = null, ProjectedAllotment[]? givenByOthers = null)
    {
        ProjectedLine[] incomes = income == 0 ? [] : [new(Salary, month.FirstDay.AddDays(4), income)];
        var projected = plots.Select(plot => new ProjectedPlot(plot.PlotId, plot.Received, 0m, 0m, [.. (givenByOthers ?? []).Where(given => given.PlotId == plot.PlotId)], [])).ToList();

        return new Monthly<ProjectedPool>(month, new ProjectedPool(1, income, allotted, income - allotted, incomes, givenToOthers ?? [], projected));
    }

    private static PlotSummary Plot(int id, string name) => new() { Id = id, PoolId = 1, Name = name, StartsOn = _january, PoolName = "Everyday", Currency = "GBP" };

    private static LineSummary Income(int id, string name) => new()
    {
        Id = id,
        Pool = new NamedPool(1, "Everyday", "GBP", Colour.Leaf),
        Kind = PlannedLineKind.Income,
        Name = name,
        Amount = new Money(2400m, "GBP"),
        Schedule = Schedule.Monthly(new DateOnly(2027, 1, 5)),
        Version = []
    };
}