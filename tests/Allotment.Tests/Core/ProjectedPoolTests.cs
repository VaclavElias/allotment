namespace Allotment.Tests.Core;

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
        [new ProjectedAllotment(20, 1, 30, 1, 200m, 200m), new ProjectedAllotment(21, 1, 40, 2, 100m, 80m)],
        [new ProjectedPlot(30, 250m, 50m, 200m, [new ProjectedAllotment(20, 1, 30, 1, 200m, 200m), new ProjectedAllotment(22, 2, 30, 1, 40m, 50m)], [new ProjectedLine(11, new DateOnly(2027, 1, 3), 50m)])]);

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
    public void WhatWasGivenToAnotherPool_IsAddedUpByThatPool_AndAPlotOfTheMonthIsFoundByItsId()
    {
        _month.GivenTo(2).Should().Be((100m, 80m));
        _month.GivenTo(1).Should().Be((200m, 200m), "the pool's own plots are a pool too");
        _month.GivenTo(3).Should().Be((0m, 0m));
        _month.GivenTo(null).Should().Be((0m, 0m), "every end is named until somebody is handed the month");

        _month.Of(30)!.Balance.Should().Be(200m);
        _month.Of(40).Should().BeNull("a plot of another pool is not among the month's own");
    }

    [Fact]
    public void SomebodyWithAccessToThisPoolAlone_IsHandedTheMonthWithoutTheOtherPool()
    {
        var seen = _month.SeenWith(new HashSet<int> { 1 });

        // What went to the other pool: no plot, no pool, and what left this one at both ends.
        seen.Allotments.Should().Equal(new ProjectedAllotment(20, 1, 30, 1, 200m, 200m), new ProjectedAllotment(21, 1, null, null, 100m, 100m));
        seen.GivenTo(null).Should().Be((100m, 100m));
        seen.GivenTo(2).Should().Be((0m, 0m));

        // What came from the other pool: no pool, and what arrived at both ends.
        seen.Plots[0].Allotments.Should().Equal(new ProjectedAllotment(20, 1, 30, 1, 200m, 200m), new ProjectedAllotment(22, null, 30, 1, 50m, 50m));

        (seen.Income, seen.Allotted, seen.Remainder).Should().Be((_month.Income, _month.Allotted, _month.Remainder), "the sums are the same for whoever looks");
        _month.SeenWith(new HashSet<int> { 1, 2 }).Should().BeEquivalentTo(_month, "with access to both pools nothing is left out");
    }

    [Fact]
    public void AnAllotment_IsHandedWithTheEndsSomebodySees()
    {
        var allotment = new ProjectedAllotment(21, 1, 40, 2, 100m, 80m);

        allotment.SeenWith(new HashSet<int> { 1, 2 }).Should().BeSameAs(allotment);
        allotment.SeenWith(new HashSet<int> { 1 }).Should().Be(new ProjectedAllotment(21, 1, null, null, 100m, 100m));
        allotment.SeenWith(new HashSet<int> { 2 }).Should().Be(new ProjectedAllotment(21, null, 40, 2, 80m, 80m));
        allotment.SeenWith(new HashSet<int>()).Should().Be(new ProjectedAllotment(21, null, null, null, 100m, 80m));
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