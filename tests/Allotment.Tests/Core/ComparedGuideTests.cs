namespace Allotment.Tests.Core;

/// <summary>
/// The guide under the table that sets a pool's plan beside its records: its points, the month and the plot
/// its examples are of, and what an example says of a month that is over, of one ahead and of the total.
/// Every figure is made up.
/// </summary>
public class ComparedGuideTests
{
    private const int Salary = 10;
    private const int Food = 20;
    private const int Bills = 21;

    private static readonly Month _january = new(2027, 1);
    private static readonly Month _march = new(2027, 3);

    [Fact]
    public void ThePoints_FollowTheTablesRows_AndLeaveOutARowTheYearHasNot()
    {
        var plain = new ComparedGuide(YearOf(InMonth(1, Sums(plots: [(Food, 400m, 380m)]))));
        var full = new ComparedGuide(YearOf(InMonth(1, Sums(plots: [(Food, 400m, 380m)], elsewhere: 20m, unexplained: 5m, moved: 30m))));

        plain.Points.Select(point => point.Key).Should().Equal("plot", "went-out", "came-in", "left", "ahead", "total");
        full.Points.Select(point => point.Key).Should().Equal("plot", "elsewhere", "unexplained", "went-out", "came-in", "left", "moved", "ahead", "total");
    }

    [Fact]
    public void TheExamples_AreOfTheMonthItIsNow_UntilACellIsPressed_AndOfAYearThatIsOverOfItsLastMonth()
    {
        var year = YearOf(InMonth(1, Sums(plots: [(Bills, 900m, 900m)])), InMonth(2, Sums()), InMonth(3, Sums(plots: [(Bills, 900m, 910m)])), InMonth(4, Sums(plots: [(Food, 400m, 0m)])));

        new ComparedGuide(year).Month.Should().Be(_march);
        new ComparedGuide(year).Plot!.Name.Should().Be("Bills", "Food says nothing in March");
        new ComparedGuide(year, _january, Food).Month.Should().Be(_january);
        new ComparedGuide(year, _january, Food).Plot!.Name.Should().Be("Food");
        new ComparedGuide(year, new Month(2026, 5)).Month.Should().Be(_march, "a month of another year gives way");
        new ComparedGuide(year with { Now = new Month(2028, 2) }).Month.Should().Be(new Month(2027, 4));
    }

    [Fact]
    public void AnExample_SetsTheRecordsBesideThePlan_WithTheTablesOwnAmounts()
    {
        var year = YearOf(
            InMonth(1, Sums(plots: [(Food, 400m, 380m), (Bills, 900m, 900m)], incomes: [(Salary, 2400m, 2400m)])),
            InMonth(2, Sums(plots: [(Food, 400m, 520m), (Bills, 900m, 900m)], incomes: [(Salary, 2400m, 2000m)], elsewhere: 30m, unexplained: 50m)));

        var points = new ComparedGuide(year, _january.AddMonths(1), Food).Points.ToDictionary(point => point.Key);

        points["plot"].Example.Should().Be("Food: 520.00 went out, 120.00 more than the 400.00 planned.");
        points["plot"].Total.Should().Be("Food: 900.00 went out over the months that have begun, 100.00 more than the 800.00 planned.");
        points["went-out"].Example.Should().Be("the plots 1,420.00 + elsewhere 30.00 + not explained 50.00 = 1,500.00; the plan said 1,300.00.");
        points["came-in"].Example.Should().Be("2,000.00 came in, 400.00 less than the 2,400.00 planned.");
        points["left"].Example.Should().Be("2,000.00 came in - 1,500.00 went out = 500.00; the plan said 1,100.00.");
        points["elsewhere"].Total.Should().Be("30.00 over the months that have begun.");
    }

    [Fact]
    public void OfAMonthAhead_AnExampleIsThePlanAlone_AndTheTotalStaysWhatHasBegun()
    {
        var year = YearOf(InMonth(1, Sums(plots: [(Food, 400m, 380m)])), InMonth(4, Sums(plots: [(Food, 400m, 0m)])));

        var points = new ComparedGuide(year, new Month(2027, 4), Food).Points.ToDictionary(point => point.Key);

        points["plot"].Example.Should().Be("Food: the plan says 400.00, and the month has not begun.");
        points["plot"].Total.Should().Be("Food: 380.00 went out over the months that have begun, 20.00 less than the 400.00 planned.");
        points["went-out"].Example.Should().Be("the plan says 400.00, and the month has not begun.");
    }

    [Fact]
    public void BeforeThePlanStarted_AnExampleSaysSo_AndTheTransfersAreWrittenOutEachWay()
    {
        var sums = Sums(isPlanned: false, plots: [(Food, null, 70m)], moved: -50m) with { TransferredIn = 560m, TransferredOut = 610m };

        var points = new ComparedGuide(YearOf(InMonth(1, sums)), _january).Points.ToDictionary(point => point.Key);

        points["plot"].Example.Should().Be("Food: 70.00 went out; the plan had not started.");
        points["moved"].Example.Should().Be("560.00 brought in - 610.00 taken out = -50.00.");
    }

    [Fact]
    public void WhereThePlanStartsWithinTheYear_TheTotalSetsThePlanBesideTheMonthsItCoversAlone()
    {
        var year = YearOf(
            InMonth(1, Sums(isPlanned: false, plots: [(Food, null, 300m)])),
            InMonth(2, Sums(plots: [(Food, 400m, 380m)], incomes: [(Salary, 2400m, 2400m)])));

        var points = new ComparedGuide(year with { Pool = year.Pool with { StartsOn = new Month(2027, 2) } }).Points.ToDictionary(point => point.Key);

        points["plot"].Total.Should().Be("Food: 680.00 went out over the months that have begun; in those the plan covers from Feb, 380.00, 20.00 less than the 400.00 planned.");
        points["came-in"].Total.Should().Be("2,400.00 came in over the months that have begun, as planned.");
        points["went-out"].Total.Should().Be("the plots 680.00; the plan said 400.00 for the months from Feb.");
    }

    [Theory]
    [InlineData("income-10", "came-in")]
    [InlineData("other-income", "came-in")]
    [InlineData("moved-in", "moved")]
    [InlineData("moved-out", "moved")]
    [InlineData("left", "left")]
    public void ARowOfWhatAnotherIsMadeOf_HasThatRowsPoint(string lineKey, string point) => ComparedGuide.PointOf(lineKey).Should().Be(point);

    private static Monthly<ComparedSums> InMonth(int month, ComparedSums sums) => new(new Month(2027, month), sums);

    // The sums of a month: each plot with its plan and its records, each income the same way, and the rest.
    private static ComparedSums Sums(bool isPlanned = true, (int PlotId, decimal? Planned, decimal Real)[]? plots = null, (int LineId, decimal? Planned, decimal Real)[]? incomes = null, decimal elsewhere = 0m, decimal unexplained = 0m, decimal moved = 0m)
    {
        var ofPlots = (plots ?? []).Select(plot => new ById<ComparedAmount>(plot.PlotId, new ComparedAmount(plot.Planned, plot.Real))).ToList();
        var ofIncomes = (incomes ?? []).Select(income => new ById<ComparedAmount>(income.LineId, new ComparedAmount(income.Planned, income.Real))).ToList();
        decimal? plannedIn = isPlanned ? ofIncomes.Sum(income => income.Amount.Planned ?? 0m) : null;
        decimal? plannedOut = isPlanned ? ofPlots.Sum(plot => plot.Amount.Planned ?? 0m) : null;

        return new ComparedSums(new ComparedAmount(plannedIn, ofIncomes.Sum(income => income.Amount.Real)), ofIncomes, 0m, ofPlots, elsewhere, unexplained, new ComparedAmount(plannedOut, ofPlots.Sum(plot => plot.Amount.Real) + elsewhere + unexplained), moved);
    }

    // A pool's year in March 2027.
    private static PoolComparison YearOf(params Monthly<ComparedSums>[] months)
    {
        var recorded = new PoolRecorded("GBP", [], new Dictionary<int, string>(), [], _january, _march, new RatesInUse(ExchangeRates.None, null, []), []);
        var pool = new PoolSummary { Id = 1, Name = "Everyday", Currency = "GBP", StartsOn = _january, Role = PoolRole.Owner, Plots = [PlotOf(Food, "Food"), PlotOf(Bills, "Bills")] };

        return new PoolComparison(pool, "GBP", 2027, months, _march, recorded, new Dictionary<int, string> { [Salary] = "Salary" });
    }

    private static PlotSummary PlotOf(int id, string name) => new() { Id = id, PoolId = 1, Name = name, StartsOn = _january, PoolName = "Everyday", Currency = "GBP" };
}