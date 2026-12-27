namespace Allotment.Tests.Core;

/// <summary>
/// The faults of the sums that the round over the code found, written down as they are: each test says one in
/// words, with the made-up figures it was found with. Nothing here says how a sum should be. The step that
/// mends a fault changes its test, moves it to the tests of the type that owns the sum, and says so.
/// </summary>
public class FaultsOfTheSumsTests
{
    private static readonly Month _january = new(2027, 1);
    private static readonly DateOnly _day = new(2027, 1, 10);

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
        RecordExplaining.IsOpen(turned.Explanation, turned.Amount).Should().BeFalse();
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
}