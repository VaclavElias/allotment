using Allotment.Domain.Planning;
using Allotment.Domain.Records;

namespace Allotment.Tests.Domain;

/// <summary>
/// The faults of the sums that the round over the code found, written down as they are: each test says one in
/// words, with the made-up figures it was found with. Nothing here says how a sum should be. The step that
/// mends a fault changes its test, moves it to the tests of the type that owns the sum, and says so.
/// </summary>
public class FaultsOfTheSumsTests
{
    private static readonly Month _january = new(2027, 1);
    private static readonly Month _february = new(2027, 2);
    private static readonly DateOnly _day = new(2027, 1, 10);

    [Fact]
    public void AnAmountDividedIntoMorePartsThanItHasCents_GivesTheLastPartTheOppositeSign_AndTheRecordsCountItAsMoneyIn()
    {
        var parts = Shares.Split(0.03m, [1, 1, 1, 1, 1], "EUR");

        parts.Should().Equal(0.01m, 0.01m, 0.01m, 0.01m, -0.01m);

        var paid = Paid(-0.03m, "EUR", Line(0.03m, "EUR", 1, 2, 3, 4, 5));
        var sums = Recorded.ByMonth([paid], "EUR", ExchangeRates.None).Should().ContainSingle().Subject.Sums;

        // Three cents went out: the sums say four went out and one came in.
        (sums.CameIn, sums.WentOut).Should().Be((0.01m, 0.04m));
    }

    [Fact]
    public void ACommitmentInAnotherCurrency_IsDividedThenConvertedByThePlan_AndConvertedThenDividedByTheRecords()
    {
        var rates = Rates(gbpPerEuro: 1.6m);
        var plan = new Plan
        {
            FirstMonth = _january,
            Months = 1,
            Pools = [new PlanPool(1, "GBP", _january)],
            Plots = [.. Enumerable.Range(1, 5).Select(plot => new PlanPlot(plot, 1, _january))],
            Lines = [new PlanLine(1, 1, PlannedLineKind.Commitment, new Money(0.05m, "EUR"), Schedule.Once(_day)) { Shares = [.. Enumerable.Range(1, 5).Select(plot => new PlanShare(plot))] }],
            Rates = rates
        };

        var planned = Projection.Run(plan)[0].Pools[0].Plots.Select(plot => plot.Spent);
        var paid = Paid(-0.05m, "EUR", Line(0.05m, "EUR", 1, 2, 3, 4, 5));
        var real = Recorded.ByMonth([paid], "GBP", rates)[0].Sums.Plots.Select(plot => plot.Amount);

        // Five cents of a euro are eight pence. The plan's parts come to ten, and the records' to eight.
        planned.Should().Equal(0.02m, 0.02m, 0.02m, 0.02m, 0.02m);
        real.Should().Equal(0.02m, 0.02m, 0.02m, 0.02m, 0.00m);
    }

    [Fact]
    public void APaymentSharedBetweenAPlotInEurosAndAPlotInPounds_ComesToOneAmountInThePlan_AndToAnotherInTheRecords()
    {
        var rates = Rates(gbpPerEuro: 0.80m);
        var plan = new Plan
        {
            FirstMonth = _january,
            Months = 1,
            Pools = [new PlanPool(1, "EUR", _january), new PlanPool(2, "GBP", _january)],
            Plots = [new PlanPlot(1, 1, _january), new PlanPlot(2, 2, _january)],
            Lines = [new PlanLine(1, 1, PlannedLineKind.Commitment, new Money(0.04m, "EUR"), Schedule.Once(_day)) { Shares = [new PlanShare(1), new PlanShare(2)] }],
            Rates = rates
        };

        var month = Projection.Run(plan)[0];
        var line = Line(0.04m, "EUR", 1, 2);

        (month.Pools[0].Plots[0].Spent, month.Pools[1].Plots[0].Spent).Should().Be((0.02m, 0.02m));

        // The plot in pounds: two pence by the plan, one by its records.
        Recorded.OfPlot([Paid(-0.04m, "EUR", line)], 1, "EUR", rates)[0].Lines[0].Amount.Should().Be(0.02m);
        Recorded.OfPlot([Paid(-0.04m, "EUR", line)], 2, "GBP", rates)[0].Lines[0].Amount.Should().Be(0.01m);

        // The pool looked at in pounds: three pence went out, two and one.
        Recorded.ByMonth([Paid(-0.04m, "EUR", line)], "GBP", rates)[0].Sums.Plots.Select(plot => plot.Amount).Should().Equal(0.02m, 0.01m);
    }

    [Fact]
    public void WhatANeedsRulePutsByForACommitmentInAnotherCurrency_IsConvertedStepByStep_AndDoesNotAddUpToThePayment()
    {
        var plan = new Plan
        {
            FirstMonth = _january,
            Months = 2,
            Pools = [new PlanPool(1, "GBP", _january)],
            Plots = [new PlanPlot(1, 1, _january)],
            Lines = [new PlanLine(1, 1, PlannedLineKind.Commitment, new Money(0.02m, "EUR"), Schedule.Once(new DateOnly(2027, 2, 10))) { Shares = [new PlanShare(1)] }],
            Rules = [new PlanRule(1, 1, 1, AllotmentRuleKind.Needs, _january)],
            Rates = Rates(gbpPerEuro: 1.6m)
        };

        var plot = Projection.Run(plan).Select(month => month.Pools[0].Plots[0]).ToList();

        // Two steps of a cent are two pence each, and the two cents paid are three: the plot keeps a penny.
        plot.Select(month => (month.Received, month.Spent, month.Balance)).Should().Equal((0.02m, 0m, 0.02m), (0.02m, 0.03m, 0.01m));
    }

    [Fact]
    public void ANeedsRule_PutsByForACommitmentOfAPoolThatHasNotStarted_WhichIsThenNotPaid()
    {
        var plan = new Plan
        {
            FirstMonth = _january,
            Months = 3,
            Pools = [new PlanPool(1, "EUR", _january), new PlanPool(2, "EUR", _february)],
            Plots = [new PlanPlot(1, 1, _january)],
            Lines = [new PlanLine(1, 2, PlannedLineKind.Commitment, new Money(10m, "EUR"), Schedule.Monthly(_day)) { Shares = [new PlanShare(1)] }],
            Rules = [new PlanRule(1, 1, 1, AllotmentRuleKind.Needs, _january)]
        };

        var plot = Projection.Run(plan).Select(month => month.Pools[0].Plots[0]).ToList();

        // January's ten are put by and never paid, since the line's pool starts in February: the plot holds them for good.
        plot.Select(month => (month.Received, month.Spent, month.Balance)).Should().Equal((10m, 0m, 10m), (10m, 10m, 10m), (10m, 10m, 10m));
    }

    [Fact]
    public void APlotThatIsGivenToFromAPoolThePlanDoesNotHold_IsGivenNothing_AndAtARateOfItsOwnADifferentAmount()
    {
        var everyday = new PlanPool(1, "EUR", _january);
        var together = new PlanPool(2, "GBP", _january);

        // A quarter of an income of 100 euros, to a plot in pounds: the plan of somebody who sees the second pool alone holds only that one.
        Given([together], 0.80m).Should().Be(0m);
        Given([everyday, together], 0.80m).Should().Be(20m);
        Given([everyday, together], 0.90m).Should().Be(22.50m);
    }

    [Fact]
    public void APoolThatHasNothingToDoWithAResult_AndNeedsARateNobodySet_EndsTheWholeRun()
    {
        var plan = new Plan
        {
            FirstMonth = _january,
            Months = 1,
            Pools = [new PlanPool(1, "EUR", _january), new PlanPool(2, "EUR", _january)],
            Plots = [new PlanPlot(1, 1, _january)],
            Lines =
            [
                new PlanLine(1, 1, PlannedLineKind.Income, new Money(100m, "EUR"), Schedule.Monthly(_day)),
                new PlanLine(2, 2, PlannedLineKind.Income, new Money(50m, "USD"), Schedule.Monthly(_day))
            ],
            Rules = [new PlanRule(1, 1, 1, AllotmentRuleKind.Percentage, _january) { Percentage = 25 }]
        };

        var run = () => Projection.Run(plan);

        // The first pool and its plot need no rate at all.
        run.Should().Throw<MissingRateException>().Which.Currency.Should().Be("USD");
    }

    [Fact]
    public void AYearThatHasNoMonthAfterItsDecember_IsReadFromAnAddress()
    {
        var year = Period.Parse("9999");

        year.Should().NotBeNull();

        var next = () => year.Value.Last.AddMonths(1);

        // A page that asks for the month after the last one of the period ends its circuit on this.
        next.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void MoneyInThatPaysACommitment_FitsNothing_AndIsNotOpen()
    {
        // A record typed by hand keeps its line when its amount is turned from money out to money in.
        var turned = new Record { Amount = 5m, Date = _day, Explanation = RecordExplanation.Line, Description = "made up" };

        RecordExplaining.Fits(RecordExplanation.Line, turned.Amount, PlannedLineKind.Commitment).Should().BeFalse();
        RecordExplaining.IsOpen(turned).Should().BeFalse();
    }

    // What the plot of the second pool is given in a month, by a rule of the first pool for a quarter of its income.
    private static decimal Given(IReadOnlyList<PlanPool> pools, decimal gbpPerEuro)
    {
        var plan = new Plan
        {
            FirstMonth = _january,
            Months = 1,
            Pools = pools,
            Plots = [new PlanPlot(10, 2, _january)],
            Lines = [new PlanLine(1, 1, PlannedLineKind.Income, new Money(100m, "EUR"), Schedule.Monthly(_day))],
            Rules = [new PlanRule(1, 1, 10, AllotmentRuleKind.Percentage, _january) { Percentage = 25 }],
            Rates = Rates(gbpPerEuro)
        };

        return Projection.Run(plan)[0].Pools.Single(pool => pool.PoolId == 2).Plots[0].Received;
    }

    private static ExchangeRates Rates(decimal gbpPerEuro) => new(new Dictionary<string, decimal> { ["GBP"] = gbpPerEuro });

    // A commitment shared equally between the plots of the given ids.
    private static PlannedLine Line(decimal amount, string currency, params int[] plotIds)
    {
        var line = new PlannedLine { Id = 1, Name = "made up", Amount = amount, Currency = currency, Kind = PlannedLineKind.Commitment };

        line.Shares.AddRange(plotIds.Select(plotId => new PlannedLineShare { PlotId = plotId, Parts = 1 }));

        return line;
    }

    // A record of an account in the given currency that pays the line.
    private static Record Paid(decimal amount, string currency, PlannedLine line) =>
        new() { Amount = amount, Date = _day, Explanation = RecordExplanation.Line, Line = line, Description = "made up", Account = new Account { Name = "made up", Currency = currency } };
}