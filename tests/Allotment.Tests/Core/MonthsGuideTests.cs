namespace Allotment.Tests.Core;

/// <summary>
/// The guide under the table of a pool's months ahead: its points, the month and the plot its examples are
/// of, and that an example is written out as a sum only where the parts add up. Every figure is made up.
/// </summary>
public class MonthsGuideTests
{
    private const int Food = 11;
    private const int Holiday = 12;

    private static readonly NamedPool _savings = new(2, "Savings", "EUR", null);

    [Fact]
    public void ThePoints_FollowTheTablesRows_AndLeaveOutARowItHasNot()
    {
        var plain = GuideOf(ProjectionOf(MonthOf(1, 1000, 700, 300, [SumsOf(Food, 700, 650, 50)])));
        var giving = GuideOf(ProjectionOf(MonthOf(1, 1000, 900, 100, [SumsOf(Food, 700, 650, 50)], [new ProjectedAllotment(1, 1, null, 2, 200, 200)])) with { OtherPools = [_savings] });

        plain.Points.Select(point => point.Key).Should().Equal("plot", "comes-in", "allotted", "month", "not-allotted", "in-plots");
        giving.Points.Select(point => point.Key).Should().Equal("plot", "given", "comes-in", "allotted", "month", "not-allotted", "in-plots");
        giving.Points[1].Example.Should().Be("200.00 given to Savings.");
    }

    [Fact]
    public void TheExamples_AreOfTheFirstMonth_AndOfTheFirstPlotThatMovesInIt_UntilACellIsPressed()
    {
        var projection = ProjectionOf(
            MonthOf(1, 1000, 700, 300, [SumsOf(Food, 0, 0, 0), SumsOf(Holiday, 700, 100, 600)]),
            MonthOf(2, 1000, 900, 400, [SumsOf(Food, 800, 650, 150), SumsOf(Holiday, 100, 0, 700)]));

        var first = GuideOf(projection);
        var pressed = GuideOf(projection, monthIndex: 1, plotId: Food);

        first.Month.Should().Be(new Month(2027, 1));
        first.Plot!.Name.Should().Be("Holiday", "nothing moves in Food in January");
        pressed.Month.Should().Be(new Month(2027, 2));
        pressed.Plot!.Name.Should().Be("Food");
        GuideOf(projection, monthIndex: 9).Month.Should().Be(new Month(2027, 2), "a month that is not shown gives way to the nearest");
    }

    [Fact]
    public void AnExample_IsTheTablesOwnAmounts_WrittenOutAsASumWhereThePartsAddUp()
    {
        var guide = GuideOf(ProjectionOf(
            MonthOf(1, 1000, 700, 300, [SumsOf(Food, 600, 550, 50), SumsOf(Holiday, 100, 0, 100)]),
            MonthOf(2, 1000, 900, 400, [SumsOf(Food, 800, 650, 200), SumsOf(Holiday, 100, 400, -200)])), monthIndex: 1, plotId: Food);

        var points = guide.Points.ToDictionary(point => point.Key);

        points["plot"].Example.Should().Be("Food held 50.00 at the end of Jan; + 800.00 allotted - 650.00 taken by its commitments = 200.00 held.");
        points["plot"].Total.Should().Be("Food was allotted 1,400.00 and its commitments took 1,200.00 over the 2 months shown.");
        points["allotted"].Example.Should().Be("Food 800.00 + Holiday 100.00 = 900.00.");
        points["month"].Example.Should().Be("1,000.00 - 900.00 = 100.00.");
        points["not-allotted"].Example.Should().Be("300.00 at the end of Jan + 100.00 of the month = 400.00.");
        points["not-allotted"].Total.Should().Be("That of the last month, February 2027: 400.00.");
        points["in-plots"].Example.Should().Be("Food 200.00 - Holiday 200.00 = 0.00.", "a plot that is short is taken off");
    }

    [Fact]
    public void WhereThePartsDoNotAddUp_TheAmountStandsAlone()
    {
        // The plot starts the month with something the table's rows do not say, and the allotments take more than the rows show.
        var guide = GuideOf(ProjectionOf(
            MonthOf(1, 1000, 700, 300, [SumsOf(Food, 600, 550, 50)]),
            MonthOf(2, 1000, 950, 999, [SumsOf(Food, 800, 650, 500)])), monthIndex: 1);

        var points = guide.Points.ToDictionary(point => point.Key);

        points["plot"].Example.Should().Be("Food: 800.00 allotted, 650.00 taken by its commitments, and 500.00 held at the end.");
        points["allotted"].Example.Should().Be("950.00.");
        points["not-allotted"].Example.Should().Be("999.00 at the end of the month.");
    }

    [Fact]
    public void WithNoMonthAndNoPlot_ThePointsHaveNoExample()
    {
        var guide = new MonthsGuide(ProjectionOf() with { Pool = PoolOf([]) }, new PoolMonthsTotals(ProjectionOf() with { Pool = PoolOf([]) }));

        guide.Month.Should().BeNull();
        guide.Plot.Should().BeNull();
        guide.Points.Should().OnlyContain(point => point.Example == null).And.NotContain(point => point.Key == "plot");
    }

    private static MonthsGuide GuideOf(PoolProjection projection, int monthIndex = 0, int? plotId = null) => new(projection, new PoolMonthsTotals(projection), monthIndex, plotId);

    private static PoolProjection ProjectionOf(params Monthly<ProjectedPool>[] months) =>
        new(PoolOf([PlotOf(Food, "Food"), PlotOf(Holiday, "Holiday")]), months, new RatesInUse(ExchangeRates.None, null, []));

    private static PoolSummary PoolOf(IReadOnlyList<PlotSummary> plots) => new()
    {
        Id = 1,
        Name = "Everyday",
        Currency = "EUR",
        StartsOn = new Month(2027, 1),
        Role = PoolRole.Owner,
        Plots = plots
    };

    private static PlotSummary PlotOf(int id, string name) => new() { Id = id, PoolId = 1, Name = name, StartsOn = new Month(2027, 1), PoolName = "Everyday", Currency = "EUR" };

    private static Monthly<ProjectedPool> MonthOf(int month, decimal income, decimal allotted, decimal remainder, IReadOnlyList<ProjectedPlot> plots, IReadOnlyList<ProjectedAllotment>? allotments = null) =>
        new(new Month(2027, month), new ProjectedPool(1, income, allotted, remainder, [], allotments ?? [], plots));

    private static ProjectedPlot SumsOf(int plotId, decimal received, decimal spent, decimal balance) => new(plotId, received, spent, balance, [], []);
}