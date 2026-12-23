using Allotment.Domain.Planning;

namespace Allotment.Tests.Domain;

public class ProjectedPoolTests
{
    // A made-up rate: one euro buys 0.80 pounds.
    private static readonly ExchangeRates _rates = new(new Dictionary<string, decimal> { ["GBP"] = 0.8m });

    // A pool in euros: 1,000 come in, 200 go to its own plot and 100 to a plot of a pool in pounds, which is
    // given 80; its plot is also given 50 by a pool in pounds, which takes 40 for it, and pays a bill of 50.
    private static readonly ProjectedPool _month = new(
        1,
        1000m,
        300m,
        700m,
        [new ProjectedLine(10, new DateOnly(2027, 1, 25), 1000m)],
        [new ProjectedAllotment(20, 1, 30, 200m, 200m), new ProjectedAllotment(21, 1, 40, 100m, 80m)],
        [new ProjectedPlot(30, 250m, 50m, 200m, [new ProjectedAllotment(20, 1, 30, 200m, 200m), new ProjectedAllotment(22, 2, 30, 40m, 50m)], [new ProjectedLine(11, new DateOnly(2027, 1, 3), 50m)])]);

    [Fact]
    public void InAnotherCurrency_EveryAmountIsConverted()
    {
        var inPounds = _month.In(_rates, "EUR", "GBP");

        inPounds.PoolId.Should().Be(1);
        (inPounds.Income, inPounds.Allotted, inPounds.Remainder).Should().Be((800m, 240m, 560m));
        inPounds.Incomes.Should().ContainSingle().Which.Should().Be(new ProjectedLine(10, new DateOnly(2027, 1, 25), 800m));

        var plot = inPounds.Plots.Should().ContainSingle().Subject;
        (plot.PlotId, plot.Received, plot.Spent, plot.Balance).Should().Be((30, 200m, 40m, 160m));
        plot.Commitments.Should().ContainSingle().Which.Amount.Should().Be(40m);
    }

    [Fact]
    public void InAnotherCurrency_AnAllotmentHasOneAmountAtBothEnds_ThatOfTheEndInThisPool()
    {
        var inPounds = _month.In(_rates, "EUR", "GBP");

        // What the pool gave away is what it took, and what its plot was given is what it got.
        inPounds.Allotments.Select(allotment => (allotment.RuleId, allotment.Taken, allotment.Given)).Should().Equal((20, 160m, 160m), (21, 80m, 80m));
        inPounds.Plots[0].Allotments.Select(allotment => (allotment.RuleId, allotment.Taken, allotment.Given)).Should().Equal((20, 160m, 160m), (22, 40m, 40m));
    }

    [Fact]
    public void InItsOwnCurrency_TheMonthIsAsItWas_AndNeedsNoRate()
    {
        _month.In(ExchangeRates.None, "CHF", "CHF").Should().BeSameAs(_month);
    }

    [Fact]
    public void ACurrencyWithNoRate_IsNamedInTheError()
    {
        var convert = () => _month.In(_rates, "EUR", "CHF");

        convert.Should().Throw<MissingRateException>().Which.Currency.Should().Be("CHF");
    }
}