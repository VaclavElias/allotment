namespace Allotment.Tests.Core;

/// <summary>
/// What the Months tab says of a pool's months taken together: the totals, what other pools were given, and
/// the first month that ends short. Every figure is made up.
/// </summary>
public class PoolMonthsTotalsTests
{
    private const int Groceries = 11;
    private const int Holiday = 12;
    private const int SavingsPool = 2;
    private const int TravelPool = 3;

    private static readonly NamedPool _savings = new(SavingsPool, "Savings", "EUR", Colour.Leaf);
    private static readonly NamedPool _travel = new(TravelPool, "Travel", "GBP", null);

    // A made-up rate: one euro buys 0.80 pounds.
    private static readonly RatesInUse _rates = new(new ExchangeRates(new Dictionary<string, decimal> { ["GBP"] = 0.8m }), null, []);

    [Fact]
    public void APoolWithNoPlot_AndNothingComingIn_HasNoTable()
    {
        var nothing = new PoolMonthsTotals(ProjectionOf([], MonthOf(1, income: 0, allotted: 0, remainder: 0)));
        var withIncome = new PoolMonthsTotals(ProjectionOf([], MonthOf(1, income: 100, allotted: 0, remainder: 100)));
        var withPlot = new PoolMonthsTotals(ProjectionOf([PlotOf(Groceries, "Groceries")], MonthOf(1, income: 0, allotted: 0, remainder: 0)));

        nothing.IsEmpty.Should().BeTrue();
        withIncome.IsEmpty.Should().BeFalse("what comes in is worth a table");
        withPlot.IsEmpty.Should().BeFalse("a plot is a row");
    }

    [Fact]
    public void WithNoMonth_EveryTotalIsNothing()
    {
        var totals = new PoolMonthsTotals(ProjectionOf([PlotOf(Groceries, "Groceries")]));

        totals.Income.Should().Be(0);
        totals.Allotted.Should().Be(0);
        totals.Change.Should().Be(0);
        totals.LastRemainder.Should().Be(0);
        totals.FirstShortMonth.Should().BeNull();
        totals.PoolsGivenTo.Should().BeEmpty();
        totals.OfPlot(Groceries).Should().Be((0m, 0m));
    }

    [Fact]
    public void TheTotals_AddTheMonthsUp_AndEndWithTheLastMonthsRemainder()
    {
        var totals = new PoolMonthsTotals(ProjectionOf(
            [],
            MonthOf(1, income: 1000, allotted: 700, remainder: 300),
            MonthOf(2, income: 1000, allotted: 1250, remainder: 50),
            MonthOf(3, income: 400, allotted: 300, remainder: 150)));

        totals.Income.Should().Be(2400);
        totals.Allotted.Should().Be(2250);
        totals.Change.Should().Be(150, "what came in less what the rules took");
        totals.LastRemainder.Should().Be(150, "the remainder is added up month by month already");
    }

    [Fact]
    public void TheFirstShortMonth_IsTheFirstThatEndsBelowNothing()
    {
        var totals = new PoolMonthsTotals(ProjectionOf(
            [],
            MonthOf(1, income: 500, allotted: 500, remainder: 0),
            MonthOf(2, income: 500, allotted: 620, remainder: -120),
            MonthOf(3, income: 500, allotted: 600, remainder: -220)));
        var enough = new PoolMonthsTotals(ProjectionOf([], MonthOf(1, income: 500, allotted: 500, remainder: 0)));
        var shortMonth = totals.FirstShortMonth;

        shortMonth.Should().NotBeNull();
        shortMonth.Month.Should().Be(new Month(2027, 2));
        shortMonth.Sums.Remainder.Should().Be(-120);
        enough.FirstShortMonth.Should().BeNull("a month that ends with nothing left is not short");
    }

    [Fact]
    public void APlotsTotal_LeavesOutTheMonthsBeforeItStarts()
    {
        var totals = new PoolMonthsTotals(ProjectionOf(
            [PlotOf(Groceries, "Groceries"), PlotOf(Holiday, "Holiday")],
            MonthOf(1, income: 1000, allotted: 400, remainder: 600, plots: [SumsOf(Groceries, received: 400, spent: 380)]),
            MonthOf(2, income: 1000, allotted: 650, remainder: 950, plots: [SumsOf(Groceries, received: 400, spent: 410), SumsOf(Holiday, received: 250, spent: 0)]),
            MonthOf(3, income: 1000, allotted: 650, remainder: 1300, plots: [SumsOf(Groceries, received: 400, spent: 395), SumsOf(Holiday, received: 250, spent: 90)])));

        totals.OfPlot(Groceries).Should().Be((1200m, 1185m));
        totals.OfPlot(Holiday).Should().Be((500m, 90m));
        totals.OfPlot(99).Should().Be((0m, 0m), "a plot that is in no month has nothing");
    }

    [Fact]
    public void ThePoolsGivenTo_AreThoseAnyMonthTookFor_InTheUsersOrder_WithTheUnseenOnesLastAsOneRow()
    {
        var totals = new PoolMonthsTotals(ProjectionOf(
            [],
            MonthOf(1, income: 1000, allotted: 300, remainder: 700, allotments: [GivenTo(TravelPool, taken: 100, given: 80), GivenTo(null, taken: 200, given: 200)]),
            MonthOf(2, income: 1000, allotted: 150, remainder: 1550, allotments: [GivenTo(TravelPool, taken: 150, given: 120)]))
            with { OtherPools = [_savings, _travel] });

        totals.PoolsGivenTo.Should().Equal(_travel, null);
        totals.TakenFor(TravelPool).Should().Be(250);
        totals.TakenFor(null).Should().Be(200);
        totals.TakenFor(SavingsPool).Should().Be(0, "nothing went there, so it has no row either");
    }

    [Fact]
    public void APoolWhoseMonthsCancelOut_IsStillARow()
    {
        var totals = new PoolMonthsTotals(ProjectionOf(
            [],
            MonthOf(1, income: 0, allotted: 50, remainder: -50, allotments: [GivenTo(SavingsPool, taken: 50, given: 50)]),
            MonthOf(2, income: 0, allotted: -50, remainder: 0, allotments: [GivenTo(SavingsPool, taken: -50, given: -50)]))
            with { OtherPools = [_savings] });

        totals.PoolsGivenTo.Should().Equal(_savings);
        totals.TakenFor(SavingsPool).Should().Be(0);
    }

    [Fact]
    public void WhatAnotherPoolWasGiven_IsSaidInItsOwnCurrency_OnlyWhereThatIsAnotherOne()
    {
        var projection = ProjectionOf(
            [],
            MonthOf(1, income: 1000, allotted: 150, remainder: 850, allotments: [GivenTo(TravelPool, taken: 100, given: 80), GivenTo(SavingsPool, taken: 50, given: 50)]),
            MonthOf(2, income: 1000, allotted: 100, remainder: 1750, allotments: [GivenTo(TravelPool, taken: 100, given: 80.5m)]))
            with { OtherPools = [_savings, _travel] };
        var totals = new PoolMonthsTotals(projection);

        totals.GivenInItsOwn(_travel).Should().Be(new Money(160.5m, "GBP"));
        totals.GivenInItsOwn(_savings).Should().BeNull("it is in the currency of the months");
        totals.GivenInItsOwn(null).Should().BeNull("of a pool the user does not see, only what left this one is said");
    }

    [Fact]
    public void InMonthsThatWereConverted_NothingIsSaidInAnotherCurrency()
    {
        var projection = ProjectionOf(
            [],
            MonthOf(1, income: 1000, allotted: 100, remainder: 900, allotments: [GivenTo(TravelPool, taken: 100, given: 80)]))
            with { OtherPools = [_travel] };
        var totals = new PoolMonthsTotals(projection.In("GBP"));

        totals.GivenInItsOwn(_travel).Should().BeNull("every amount is in one currency then");
        totals.TakenFor(TravelPool).Should().Be(80);
        totals.Income.Should().Be(800);
    }

    [Fact]
    public void WhatThePlotsHold_IsTheirBalancesTogether_AndTheTotalIsTheLastMonths()
    {
        var first = MonthOf(1, income: 500, allotted: 300, remainder: 200, plots: [SumsOf(Groceries, 200, 150), SumsOf(Holiday, 100, 0)]);
        var second = MonthOf(2, income: 500, allotted: 300, remainder: 400, plots: [SumsOf(Groceries, 200, 260), SumsOf(Holiday, 100, 0)]);
        var totals = new PoolMonthsTotals(ProjectionOf([PlotOf(Groceries, "Groceries"), PlotOf(Holiday, "Holiday")], first, second));

        PoolMonthsTotals.InPlots(first.Sums).Should().Be(150);
        PoolMonthsTotals.InPlots(second.Sums).Should().Be(40, "one plot's shortfall stands against what another holds");
        totals.LastInPlots.Should().Be(40);
        new PoolMonthsTotals(ProjectionOf([])).LastInPlots.Should().Be(0);
    }

    private static PoolProjection ProjectionOf(IReadOnlyList<PlotSummary> plots, params Monthly<ProjectedPool>[] months) => new(
        new PoolSummary
        {
            Id = 1,
            Name = "Everyday",
            Currency = "EUR",
            Colour = Colour.Leaf,
            StartsOn = new Month(2027, 1),
            Role = PoolRole.Owner,
            Plots = plots
        },
        months,
        _rates);

    private static PlotSummary PlotOf(int id, string name) => new()
    {
        Id = id,
        PoolId = 1,
        Name = name,
        StartsOn = new Month(2027, 1),
        PoolName = "Everyday",
        Currency = "EUR"
    };

    private static Monthly<ProjectedPool> MonthOf(
        int month,
        decimal income,
        decimal allotted,
        decimal remainder,
        IReadOnlyList<ProjectedPlot>? plots = null,
        IReadOnlyList<ProjectedAllotment>? allotments = null) =>
        new(new Month(2027, month), new ProjectedPool(1, income, allotted, remainder, [], allotments ?? [], plots ?? []));

    private static ProjectedPlot SumsOf(int plotId, decimal received, decimal spent) => new(plotId, received, spent, received - spent, [], []);

    // An allotment of this pool to a plot of another one; with no pool, of one the user has no access to.
    private static ProjectedAllotment GivenTo(int? toPoolId, decimal taken, decimal given) => new(1, 1, null, toPoolId, taken, given);
}