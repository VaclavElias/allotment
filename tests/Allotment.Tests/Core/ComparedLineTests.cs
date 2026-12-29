namespace Allotment.Tests.Core;

/// <summary>
/// The rows of the two tables that set a plan beside its records (D60): which rows a year has, in which
/// order the plots stand, which years can be shown, and what the total says of a plan that starts mid-year.
/// </summary>
public class ComparedLineTests
{
    private const int Salary = 10;
    private const int Bonus = 11;
    private const int Food = 20;
    private const int Bills = 21;
    private const int Holiday = 22;
    private const int Rent = 30;
    private const int Internet = 31;

    private static readonly Month _january = new(2027, 1);
    private static readonly Month _march = new(2027, 3);

    [Fact]
    public void ThePlots_StandAsTheyWereAdded_ByName_OrByAnAmountOfTheTotal()
    {
        // Food took the most, Bills had the largest plan, and the holidays took the most beyond their plan.
        var comparison = Pool(InMonth(_january, Sums(plots: [(Food, 400m, 520m), (Bills, 900m, 510m), (Holiday, 50m, 300m)])));

        Ids(comparison.PlotsIn(PlotOrder.Added)).Should().Equal(Food, Bills, Holiday);
        Ids(comparison.PlotsIn(PlotOrder.Name)).Should().Equal(Bills, Food, Holiday);
        Ids(comparison.PlotsIn(PlotOrder.Total)).Should().Equal(Food, Bills, Holiday);
        Ids(comparison.PlotsIn(PlotOrder.Plan)).Should().Equal(Bills, Food, Holiday);
        Ids(comparison.PlotsIn(PlotOrder.OverPlan)).Should().Equal(Holiday, Food, Bills);
    }

    [Fact]
    public void PlotsThatAreLevel_StandByName_AndOverThePlanTheOneThatTookTheMostComesFirst()
    {
        var level = Pool(InMonth(_january, Sums(plots: [(Food, 100m, 100m), (Bills, 100m, 100m), (Holiday, 100m, 100m)])));

        Ids(level.PlotsIn(PlotOrder.Total)).Should().Equal(Bills, Food, Holiday);
        Ids(level.PlotsIn(PlotOrder.Plan)).Should().Equal(Bills, Food, Holiday);

        // Each is 50 over its plan, and the holidays took the most.
        var over = Pool(InMonth(_january, Sums(plots: [(Food, 100m, 150m), (Bills, 200m, 250m), (Holiday, 300m, 350m)])));

        Ids(over.PlotsIn(PlotOrder.OverPlan)).Should().Equal(Holiday, Bills, Food);
    }

    [Fact]
    public void OverThePlan_IsOfTheMonthsThePlanCovers_AndAMonthAheadCountsForNothing()
    {
        // February has records and no plan, and April is ahead: neither says that a plot is over its plan.
        var comparison = Pool(
            InMonth(_january, Sums(plots: [(Food, 100m, 90m), (Bills, 100m, 120m)])),
            InMonth(_january.AddMonths(1), Sums(isPlanned: false, plots: [(Food, null, 500m)])),
            InMonth(_march.AddMonths(1), Sums(plots: [(Food, 900m, 0m)])));

        Ids(comparison.PlotsIn(PlotOrder.OverPlan)).Should().Equal(Bills, Holiday, Food);
        Ids(comparison.PlotsIn(PlotOrder.Total)).Should().Equal(Food, Bills, Holiday);
    }

    [Fact]
    public void UnderThePlots_StandWhatWentElsewhere_AndWhatNobodyExplained_WhereTheYearHasAny()
    {
        Pool(InMonth(_january, Sums())).OtherLines().Should().BeEmpty();

        var lines = Pool(InMonth(_january, Sums(elsewhere: 40m, unexplained: 25m))).OtherLines();

        lines.Select(line => (line.Key, line.Name, line.IsRealAlone, line.LeadsTo)).Should().Equal(
            ("elsewhere", "Elsewhere", true, (PoolTab?)null),
            ("unexplained", "Not explained", true, PoolTab.Records));
        lines[0].Of(Sums(elsewhere: 40m)).Should().Be(new ComparedAmount(null, 40m));
        lines[1].Of(Sums(unexplained: 25m)).Should().Be(new ComparedAmount(null, 25m));

        Pool(InMonth(_january, Sums(unexplained: 25m))).OtherLines().Select(line => line.Key).Should().Equal("unexplained");
    }

    [Fact]
    public void AtTheFoot_StandWhatWentOut_WhatCameIn_AndWhatThatLeft_AndTheTransfersWhereThereAreAny()
    {
        var plain = Pool(InMonth(_january, Sums())).FootLines(showsIncomes: true);

        plain.Select(line => line.Key).Should().Equal("went-out", "came-in", "left");
        plain[1].HasParts.Should().BeFalse("no income to show under what came in");

        var sums = Sums(incomes: [(Salary, 2400m, 2400m), (Bonus, null, 300m)], otherIncome: 50m, moved: -500m);
        var comparison = Pool(InMonth(_january, sums));

        comparison.FootLines(showsIncomes: false).Select(line => (line.Key, line.HasParts)).Should().Equal(("went-out", false), ("came-in", true), ("left", false), ("moved", true));

        var lines = comparison.FootLines(showsIncomes: true);

        lines.Select(line => (line.Key, line.Name, line.IsPart, line.LeadsTo)).Should().Equal(
            ("went-out", "Went out", false, (PoolTab?)null),
            ("came-in", "Came in", false, null),
            ("income-11", "Bonus", true, PoolTab.Lines),
            ("income-10", "Salary", true, PoolTab.Lines),
            ("other-income", "Other income", true, null),
            ("left", "Left", false, null),
            ("moved", "Transfers", false, null));
        lines[2].Of(sums).Should().Be(new ComparedAmount(null, 300m));
        lines[3].Of(sums).Should().Be(new ComparedAmount(2400m, 2400m));
        lines[4].Of(sums).Should().Be(new ComparedAmount(null, 50m));
        lines[5].Of(sums).Should().Be(sums.Left);
        lines[6].Of(sums).Should().Be(new ComparedAmount(null, -500m));
        (lines[6].IsSigned, lines[6].IsRealAlone, lines[5].IsStrong, lines[5].IsIncome, lines[0].IsStrong).Should().Be((true, true, true, true, true));
    }

    [Fact]
    public void AnIncomeWhoseLineIsGone_IsStillARow()
    {
        var comparison = Pool(InMonth(_january, Sums(incomes: [(99, null, 80m)])));

        comparison.FootLines(showsIncomes: true).Select(line => line.Name).Should().Equal("Went out", "Came in", "An income", "Left");
    }

    [Fact]
    public void TheYearsOfAPool_RunFromTheFirstRecordOrThePlansStart_ToThisYear()
    {
        var plain = Pool(InMonth(_january, Sums())).Years;
        var withRecords = Pool(new Month(2025, 6), InMonth(_january, Sums())).Years;
        var planFirst = (Pool(new Month(2025, 6), InMonth(_january, Sums())) with { Pool = PoolOf(new Month(2024, 9)) }).Years;
        var planAhead = (Pool(InMonth(_january, Sums())) with { Pool = PoolOf(new Month(2028, 1)) }).Years;

        (plain.FirstYear, plain.LastYear).Should().Be((2027, 2027));
        (withRecords.FirstYear, withRecords.LastYear).Should().Be((2025, 2027));
        (planFirst.FirstYear, planFirst.LastYear).Should().Be((2024, 2027));
        (planAhead.FirstYear, planAhead.LastYear).Should().Be((2027, 2027), "a year ahead has no record to set its plan beside");
        withRecords.CanStep(Period.OfYear(2027), -1).Should().BeTrue();
        withRecords.CanStep(Period.OfYear(2027), 1).Should().BeFalse();
    }

    [Fact]
    public void TheTotalOfAPool_SaysFromWhichMonth_WhereThePlanStartsWithinTheYear()
    {
        Pool(InMonth(_january, Sums())).TotalNote.Should().BeNull();
        (Pool(InMonth(_january, Sums())) with { Pool = PoolOf(_march) }).TotalNote.Should().Be(" from Mar");
        (Pool(InMonth(_january, Sums())) with { Pool = PoolOf(new Month(2026, 3)) }).TotalNote.Should().BeNull("the plan covers the whole year");
    }

    [Fact]
    public void TheRowsOfAPlot_AreItsCommitmentsByName_ThenWhatWentOutWithNone()
    {
        var sums = new ComparedPlotSums([new(Rent, new ComparedAmount(900m, 900m)), new(Internet, new ComparedAmount(30m, 0m)), new(98, new ComparedAmount(null, 12m))], 45m, new ComparedAmount(930m, 957m));
        var comparison = Plot(new Monthly<ComparedPlotSums>(_january, sums));

        var lines = comparison.Lines();

        lines.Select(line => (line.Key, line.Name, line.LeadsTo, line.IsRealAlone)).Should().Equal(
            ("line-98", "A commitment", PoolTab.Lines, false),
            ("line-31", "Internet", PoolTab.Lines, false),
            ("line-30", "Rent", PoolTab.Lines, false),
            ("other", "No commitment", (PoolTab?)null, true));
        lines[2].Of(sums).Should().Be(new ComparedAmount(900m, 900m));
        lines[3].Of(sums).Should().Be(new ComparedAmount(null, 45m));
        PlotComparison.WentOut.Of(sums).Should().Be(new ComparedAmount(930m, 957m));
        (PlotComparison.WentOut.Key, PlotComparison.WentOut.IsStrong).Should().Be(("went-out", true));

        var plain = new ComparedPlotSums([new(Rent, new ComparedAmount(900m, 900m))], 0m, new ComparedAmount(900m, 900m));

        Plot(new Monthly<ComparedPlotSums>(_january, plain)).Lines().Select(line => line.Key).Should().Equal("line-30");
        Plot().Lines().Should().BeEmpty();
    }

    [Fact]
    public void TheYearsOfAPlot_RunFromItsFirstRecord_AndItsTotalSaysFromWhichMonthItsPlanStarts()
    {
        var planned = new ComparedPlotSums([], 0m, new ComparedAmount(100m, 0m));
        var notPlanned = new ComparedPlotSums([], 0m, new ComparedAmount(null, 30m));

        var years = (Plot() with { First = new Month(2025, 6) }).Years;

        (years.FirstYear, years.LastYear).Should().Be((2025, 2027));
        (Plot().Years.FirstYear, Plot().Years.LastYear).Should().Be((2027, 2027));

        Plot(new Monthly<ComparedPlotSums>(_january, planned)).TotalNote.Should().BeNull();
        Plot(new Monthly<ComparedPlotSums>(_january, notPlanned), new Monthly<ComparedPlotSums>(_january.AddMonths(1), planned)).TotalNote.Should().Be(" from Feb");
        Plot(new Monthly<ComparedPlotSums>(_january, notPlanned)).TotalNote.Should().BeNull("there is no plan to say the start of");
    }

    private static IEnumerable<int> Ids(IReadOnlyList<PlotSummary> plots) => plots.Select(plot => plot.Id);

    [Fact]
    public void TheTransfers_OpenIntoWhatTheyBroughtAndWhatTheyTook()
    {
        var sums = Sums(moved: -50m) with { TransferredIn = 560m, TransferredOut = 610m };
        var comparison = Pool(InMonth(_january, sums));

        comparison.FootLines(showsIncomes: false).Select(line => line.Key).Should().Equal("went-out", "came-in", "left", "moved");

        var lines = comparison.FootLines(showsIncomes: false, showsTransfers: true);

        lines.Select(line => (line.Key, line.IsPart)).Should().Equal(("went-out", false), ("came-in", false), ("left", false), ("moved", false), ("moved-in", true), ("moved-out", true));
        lines[4].Of(comparison.SoFar).Real.Should().Be(560m);
        lines[5].Of(comparison.SoFar).Real.Should().Be(-610m, "the two add up to the row above");
    }

    [Fact]
    public void TheTotalOfWhatCameIn_IsMarkedByTheMonthsThatAreOver()
    {
        var comparison = Pool(
            InMonth(_january, Sums(incomes: [(Salary, 2400m, 2000m)])),
            InMonth(_january.AddMonths(1), Sums(incomes: [(Salary, 2400m, 2400m)])),
            InMonth(_january.AddMonths(2), Sums(incomes: [(Salary, 2400m, 100m)])));

        comparison.Now.Should().Be(_march);
        comparison.PlannedSoFar.CameIn.Should().Be(new ComparedAmount(7200m, 4500m));
        comparison.PlannedOver.CameIn.Should().Be(new ComparedAmount(4800m, 4400m), "March is not over, and what it lacks is no shortfall yet");
        comparison.PlannedOver.Left.IsShort.Should().BeTrue();
    }

    private static Monthly<ComparedSums> InMonth(Month month, ComparedSums sums) => new(month, sums);

    // The sums of a month: each plot with its plan and its records, each income the same way, and the rest.
    // A month with no plan has no planned amount at all.
    private static ComparedSums Sums(bool isPlanned = true, (int PlotId, decimal? Planned, decimal Real)[]? plots = null, (int LineId, decimal? Planned, decimal Real)[]? incomes = null, decimal otherIncome = 0m, decimal elsewhere = 0m, decimal unexplained = 0m, decimal moved = 0m)
    {
        var ofPlots = (plots ?? []).Select(plot => new ById<ComparedAmount>(plot.PlotId, new ComparedAmount(plot.Planned, plot.Real))).ToList();
        var ofIncomes = (incomes ?? []).Select(income => new ById<ComparedAmount>(income.LineId, new ComparedAmount(income.Planned, income.Real))).ToList();
        decimal? plannedIn = isPlanned ? ofIncomes.Sum(income => income.Amount.Planned ?? 0m) : null;
        decimal? plannedOut = isPlanned ? ofPlots.Sum(plot => plot.Amount.Planned ?? 0m) : null;
        var cameIn = new ComparedAmount(plannedIn, ofIncomes.Sum(income => income.Amount.Real) + otherIncome);
        var wentOut = new ComparedAmount(plannedOut, ofPlots.Sum(plot => plot.Amount.Real) + elsewhere + unexplained);

        return new ComparedSums(cameIn, ofIncomes, otherIncome, ofPlots, elsewhere, unexplained, wentOut, moved);
    }

    // A pool's year in March 2027, with its first record in the month given, or with none.
    private static PoolComparison Pool(params Monthly<ComparedSums>[] months) => Pool(null, months);

    private static PoolComparison Pool(Month? firstRecord, params Monthly<ComparedSums>[] months)
    {
        var recorded = new PoolRecorded("GBP", [], new Dictionary<int, string>(), [], firstRecord, firstRecord is null ? null : _march, new RatesInUse(ExchangeRates.None, null, []), []);

        return new PoolComparison(PoolOf(_january), "GBP", 2027, months, _march, recorded, new Dictionary<int, string> { [Salary] = "Salary", [Bonus] = "Bonus" });
    }

    private static PoolSummary PoolOf(Month startsOn) => new()
    {
        Id = 1,
        Name = "Everyday",
        Currency = "GBP",
        StartsOn = startsOn,
        Role = PoolRole.Owner,
        Plots = [PlotOf(Food, "Food"), PlotOf(Bills, "Bills"), PlotOf(Holiday, "Holiday")]
    };

    private static PlotComparison Plot(params Monthly<ComparedPlotSums>[] months) =>
        new(PlotOf(Bills, "Bills"), "GBP", 2027, months, _march, null, null, new Dictionary<int, string> { [Rent] = "Rent", [Internet] = "Internet" });

    private static PlotSummary PlotOf(int id, string name) => new() { Id = id, PoolId = 1, Name = name, StartsOn = _january, PoolName = "Everyday", Currency = "GBP" };
}