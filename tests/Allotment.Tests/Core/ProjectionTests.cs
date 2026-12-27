namespace Allotment.Tests.Core;

/// <summary>
/// The projection, with made-up figures. Pool 1 is personal and in pounds; where there is a second one,
/// pool 2 is a house in euros. Plots are numbered from 10, lines from 100 and rules from 200.
/// </summary>
public class ProjectionTests
{
    private const int Personal = 1;
    private const int House = 2;

    private static readonly Month _january = new(2027, 1);

    // Made-up rate: one euro buys 0.80 pounds.
    private static readonly ExchangeRates _rates = new(new Dictionary<string, decimal> { ["GBP"] = 0.8m });

    [Fact]
    public void AMonth_TakesTheIncome_GivesThePlotWhatItNeeds_PaysTheCommitment_AndCarriesTheRest()
    {
        var plan = PersonalPlan(3) with
        {
            Plots = [new PlanPlot(10, Personal, _january)],
            Lines = [Salary(3000m), Commitment(101, 400m, Schedule.Monthly(new DateOnly(2027, 1, 5)), new PlotShare(10, "GBP"))],
            Rules = [new PlanRule(200, Personal, 10, AllotmentRuleKind.Needs, _january)]
        };

        var months = Projection.Run(plan);

        months.Select(month => month.Month).Should().Equal(_january, new Month(2027, 2), new Month(2027, 3));

        var pool = months[0].Pools.Should().ContainSingle().Subject;
        pool.Should().BeEquivalentTo(new { PoolId = Personal, Income = 3000m, Allotted = 400m, Remainder = 2600m });
        pool.Incomes.Should().Equal(new ProjectedLine(100, new DateOnly(2027, 1, 28), 3000m));
        pool.Allotments.Should().Equal(new ProjectedAllotment(200, Personal, 10, Personal, 400m, 400m));

        var plot = pool.Plots.Should().ContainSingle().Subject;
        plot.Should().BeEquivalentTo(new { PlotId = 10, Received = 400m, Spent = 400m, Balance = 0m });
        plot.Commitments.Should().Equal(new ProjectedLine(101, new DateOnly(2027, 1, 5), 400m));

        months[1].Pools[0].Remainder.Should().Be(5200m);
        months[2].Pools[0].Remainder.Should().Be(7800m);
    }

    [Fact]
    public void AYearlyBill_IsPutByATwelfthEachMonth_AndThePlotHasItWhenItComes()
    {
        var plan = PersonalPlan(24) with
        {
            Plots = [new PlanPlot(10, Personal, _january)],
            Lines = [Salary(3000m), Commitment(101, 100m, Schedule.Yearly(new DateOnly(2027, 12, 15)), new PlotShare(10, "GBP"))],
            Rules = [new PlanRule(200, Personal, 10, AllotmentRuleKind.Needs, _january)]
        };

        var plots = Projection.Run(plan).Select(month => month.Pools[0].Plots[0]).ToList();

        plots.Take(12).Should().OnlyContain(plot => plot.Received == 8.33m || plot.Received == 8.34m);
        plots[10].Balance.Should().Be(91.67m);
        plots[11].Should().BeEquivalentTo(new { Received = 8.33m, Spent = 100m, Balance = 0m });
        plots[23].Should().BeEquivalentTo(new { Spent = 100m, Balance = 0m }, "the second year is put by as the first was");
    }

    [Fact]
    public void APlotThatStartsLate_IsShortWhenTheBillComes()
    {
        var plan = PersonalPlan(12) with
        {
            Plots = [new PlanPlot(10, Personal, new Month(2027, 10))],
            Lines = [Salary(3000m), Commitment(101, 600m, Schedule.Yearly(new DateOnly(2027, 12, 15)), new PlotShare(10, "GBP"))],
            Rules = [new PlanRule(200, Personal, 10, AllotmentRuleKind.Needs, _january)]
        };

        var months = Projection.Run(plan);

        months[8].Pools[0].Plots.Should().BeEmpty("the plot has not started in September");
        months[9].Pools[0].Plots[0].Received.Should().Be(50m);
        months[11].Pools[0].Plots[0].Balance.Should().Be(-450m);
    }

    [Fact]
    public void AnOpeningBalance_ClosesTheGapOfALateStart()
    {
        var plan = PersonalPlan(12) with
        {
            Plots = [new PlanPlot(10, Personal, new Month(2027, 10), OpeningBalance: 450m)],
            Lines = [Salary(3000m), Commitment(101, 600m, Schedule.Yearly(new DateOnly(2027, 12, 15)), new PlotShare(10, "GBP"))],
            Rules = [new PlanRule(200, Personal, 10, AllotmentRuleKind.Needs, _january)]
        };

        Projection.Run(plan)[11].Pools[0].Plots[0].Balance.Should().Be(0m);
    }

    [Fact]
    public void ACommitmentThatFallsOnce_IsSpreadFromTheRulesStartToItsMonth_AndNeedsNothingAfter()
    {
        var plan = PersonalPlan(6) with
        {
            Plots = [new PlanPlot(10, Personal, _january)],
            Lines = [Salary(3000m), Commitment(101, 1000m, Schedule.Once(new DateOnly(2027, 4, 10)), new PlotShare(10, "GBP"))],
            Rules = [new PlanRule(200, Personal, 10, AllotmentRuleKind.Needs, _january)]
        };

        var plots = Projection.Run(plan).Select(month => month.Pools[0].Plots[0]).ToList();

        plots.Select(plot => plot.Received).Should().Equal(250m, 250m, 250m, 250m, 0m, 0m);
        plots.Select(plot => plot.Balance).Should().Equal(250m, 500m, 750m, 0m, 0m, 0m);
    }

    [Fact]
    public void AFixedRule_GivesItsAmountFromItsFirstMonthToItsLast()
    {
        var plan = PersonalPlan(4) with
        {
            Plots = [new PlanPlot(10, Personal, _january)],
            Lines = [Salary(3000m)],
            Rules =
            [
                new PlanRule(200, Personal, 10, AllotmentRuleKind.Fixed, new Month(2027, 2)) { Amount = new Money(150m, "GBP"), Until = new Month(2027, 3) }
            ]
        };

        var months = Projection.Run(plan);

        months.Select(month => month.Pools[0].Plots[0].Balance).Should().Equal(0m, 150m, 300m, 300m);
        months[3].Pools[0].Remainder.Should().Be(11700m);
    }

    [Fact]
    public void APercentageRule_GivesThatPartOfTheMonthsIncome_Rounded()
    {
        var plan = PersonalPlan(1) with
        {
            Plots = [new PlanPlot(10, Personal, _january)],
            Lines = [Salary(2555.55m), Income(102, 300m, Schedule.Once(new DateOnly(2027, 2, 1)))],
            Rules = [new PlanRule(200, Personal, 10, AllotmentRuleKind.Percentage, _january) { Percentage = 10m }]
        };

        var pool = Projection.Run(plan)[0].Pools[0];

        pool.Plots[0].Received.Should().Be(255.56m);
        pool.Remainder.Should().Be(2299.99m);
    }

    [Fact]
    public void ATargetRule_BringsThePlotToItsTargetByItsMonth_AndThenGivesNothing()
    {
        var plan = PersonalPlan(13) with
        {
            Plots = [new PlanPlot(10, Personal, _january, OpeningBalance: 300m, Target: 1200m, TargetMonth: new Month(2027, 12))],
            Lines = [Salary(3000m)],
            Rules = [new PlanRule(200, Personal, 10, AllotmentRuleKind.Target, _january)]
        };

        var plots = Projection.Run(plan).Select(month => month.Pools[0].Plots[0]).ToList();

        plots.Take(12).Should().OnlyContain(plot => plot.Received == 75m);
        plots[11].Balance.Should().Be(1200m);
        plots[12].Should().BeEquivalentTo(new { Received = 0m, Balance = 1200m });
    }

    [Fact]
    public void RulesAreWorkedOutInTheirOrder_SoATargetCountsWhatAnEarlierRuleGave()
    {
        var plan = PersonalPlan(1) with
        {
            Plots = [new PlanPlot(10, Personal, _january, Target: 1200m, TargetMonth: new Month(2027, 12))],
            Lines = [Salary(3000m)],
            Rules =
            [
                new PlanRule(200, Personal, 10, AllotmentRuleKind.Target, _january) { Position = 1 },
                new PlanRule(201, Personal, 10, AllotmentRuleKind.Fixed, _january) { Amount = new Money(60m, "GBP"), Position = 0 }
            ]
        };

        var plot = Projection.Run(plan)[0].Pools[0].Plots[0];

        plot.Allotments.Select(allotment => (allotment.RuleId, allotment.Given)).Should().Equal((201, 60m), (200, 95m));
    }

    [Fact]
    public void APlanThatAllotsMoreThanComesIn_LeavesARemainderBelowZero()
    {
        var plan = PersonalPlan(2) with
        {
            Plots = [new PlanPlot(10, Personal, _january)],
            Lines = [Salary(1000m)],
            Rules = [new PlanRule(200, Personal, 10, AllotmentRuleKind.Fixed, _january) { Amount = new Money(1200m, "GBP") }]
        };

        var months = Projection.Run(plan);

        months.Select(month => month.Pools[0].Remainder).Should().Equal(-200m, -400m);
        months[1].Pools[0].Plots[0].Balance.Should().Be(2400m);
    }

    [Fact]
    public void ACommitment_GoesOutOfThePlotsOfItsShares_OfAnotherPoolToo()
    {
        var plan = TwoPoolPlan(1) with
        {
            Plots = [new PlanPlot(10, Personal, _january, OpeningBalance: 100m), new PlanPlot(20, House, _january, OpeningBalance: 100m)],
            Lines = [Commitment(101, 90m, Schedule.Monthly(new DateOnly(2027, 1, 12)), new PlotShare(20, "EUR", 2), new PlotShare(10, "GBP", 1))]
        };

        var pools = Projection.Run(plan)[0].Pools;

        pools.Single(pool => pool.PoolId == Personal).Plots[0].Should().BeEquivalentTo(new { Spent = 30m, Balance = 70m });
        pools.Single(pool => pool.PoolId == House).Plots[0].Should().BeEquivalentTo(new { Spent = 75m, Balance = 25m }, "60 pounds are 75 euros");
    }

    [Fact]
    public void ARule_FeedsAPlotOfAnotherPool_InThatPoolsCurrency()
    {
        var plan = TwoPoolPlan(1) with
        {
            Plots = [new PlanPlot(20, House, _january), new PlanPlot(21, House, _january)],
            Lines =
            [
                Salary(3000m),
                new PlanLine(101, House, PlannedLineKind.Commitment, new Money(250m, "EUR"), Schedule.Monthly(new DateOnly(2027, 1, 20))) { Shares = [new PlotShare(21, "EUR")] }
            ],
            Rules =
            [
                new PlanRule(200, Personal, 20, AllotmentRuleKind.Fixed, _january) { Amount = new Money(300m, "EUR") },
                new PlanRule(201, Personal, 21, AllotmentRuleKind.Needs, _january) { Position = 1 }
            ]
        };

        var pools = Projection.Run(plan)[0].Pools;
        var personal = pools.Single(pool => pool.PoolId == Personal);
        var house = pools.Single(pool => pool.PoolId == House);

        personal.Allotments.Should().Equal(new ProjectedAllotment(200, Personal, 20, House, 240m, 300m), new ProjectedAllotment(201, Personal, 21, House, 200m, 250m));
        personal.Should().BeEquivalentTo(new { Allotted = 440m, Remainder = 2560m });
        house.Should().BeEquivalentTo(new { Income = 0m, Allotted = 0m, Remainder = 0m });
        house.Plots.Select(plot => plot.Balance).Should().Equal(300m, 0m);
    }

    [Fact]
    public void AnAmountThatChanges_IsTheOldLineEnded_AndANewOneBegun()
    {
        var plan = PersonalPlan(8) with
        {
            Lines =
            [
                Income(100, 3000m, Schedule.Monthly(new DateOnly(2027, 1, 28), new DateOnly(2027, 6, 30))),
                Income(101, 3200m, Schedule.Monthly(new DateOnly(2027, 7, 28)))
            ]
        };

        Projection.Run(plan).Select(month => month.Pools[0].Income).Should().Equal(3000m, 3000m, 3000m, 3000m, 3000m, 3000m, 3200m, 3200m);
    }

    [Fact]
    public void TheMonthsBeforeTheFirstOneAskedFor_AreWorkedOut_AndLeftOut()
    {
        var plan = PersonalPlan(2) with
        {
            FirstMonth = new Month(2027, 3),
            Pools = [new PlanPool(Personal, "GBP", _january, OpeningRemainder: 500m)],
            Lines = [Salary(1000m)]
        };

        var months = Projection.Run(plan);

        months.Select(month => month.Month).Should().Equal(new Month(2027, 3), new Month(2027, 4));
        months[0].Pools[0].Remainder.Should().Be(3500m, "the pool opened with 500 and took three salaries");
    }

    [Fact]
    public void APool_IsNotInTheMonthsBeforeItsPlanStarts()
    {
        var plan = new Plan
        {
            FirstMonth = _january,
            Months = 3,
            Pools = [new PlanPool(Personal, "GBP", new Month(2027, 3), OpeningRemainder: 500m)],
            Lines = [Salary(1000m)]
        };

        var months = Projection.Run(plan);

        months[0].Pools.Should().BeEmpty();
        months[1].Pools.Should().BeEmpty();
        months[2].Pools.Should().ContainSingle().Which.Remainder.Should().Be(1500m);
    }

    [Fact]
    public void AShareOfAPlotThePlanDoesNotHold_IsLeftOut_AndTheOthersKeepTheirAmounts()
    {
        var plan = PersonalPlan(1) with
        {
            Plots = [new PlanPlot(10, Personal, _january)],
            Lines = [Commitment(101, 90m, Schedule.Monthly(new DateOnly(2027, 1, 12)), new PlotShare(99, "GBP", 2), new PlotShare(10, "GBP", 1))],
            Rules = [new PlanRule(200, Personal, 10, AllotmentRuleKind.Needs, _january)]
        };

        var plot = Projection.Run(plan)[0].Pools[0].Plots[0];

        plot.Should().BeEquivalentTo(new { Received = 30m, Spent = 30m, Balance = 0m });
    }

    [Fact]
    public void WhatANeedsRulePutsByForACommitmentInAnotherCurrency_IsSteppedInThePlotsCurrency_AndAddsUpToThePayment()
    {
        var plan = PersonalPlan(2) with
        {
            Plots = [new PlanPlot(10, Personal, _january)],
            Lines = [new PlanLine(101, Personal, PlannedLineKind.Commitment, new Money(0.02m, "EUR"), Schedule.Once(new DateOnly(2027, 2, 10))) { Shares = [new PlotShare(10, "GBP")] }],
            Rules = [new PlanRule(200, Personal, 10, AllotmentRuleKind.Needs, _january)],
            Rates = new ExchangeRates(new Dictionary<string, decimal> { ["GBP"] = 1.6m })
        };

        var plot = Projection.Run(plan).Select(month => month.Pools[0].Plots[0]).ToList();

        // Two cents of a euro are three pence at 1.6: two are put by and then one, and the plot holds nothing after it paid.
        plot.Select(month => (month.Received, month.Spent, month.Balance)).Should().Equal((0.02m, 0m, 0.02m), (0.01m, 0.03m, 0m));
    }

    [Fact]
    public void ANeedsRule_PutsNothingByForWhatFallsBeforeItsLinesPoolStarts_WhichIsNotPaid()
    {
        var february = _january.AddMonths(1);
        var plan = new Plan
        {
            FirstMonth = _january,
            Months = 3,
            Pools = [new PlanPool(Personal, "EUR", _january), new PlanPool(House, "EUR", february)],
            Plots = [new PlanPlot(10, Personal, _january)],
            Lines = [new PlanLine(101, House, PlannedLineKind.Commitment, new Money(10m, "EUR"), Schedule.Monthly(new DateOnly(2027, 1, 10))) { Shares = [new PlotShare(10, "EUR")] }],
            Rules = [new PlanRule(200, Personal, 10, AllotmentRuleKind.Needs, _january)]
        };

        var plot = Projection.Run(plan).Select(month => month.Pools[0].Plots[0]).ToList();

        // The line's pool starts in February: January's ten are neither paid nor put by, and the plot holds nothing over.
        plot.Select(month => (month.Received, month.Spent, month.Balance)).Should().Equal((0m, 0m, 0m), (10m, 10m, 0m), (10m, 10m, 0m));
    }

    [Fact]
    public void ACommitmentThatNeverFallsInTheMonths_AsksForNoRate()
    {
        var plan = PersonalPlan(2) with
        {
            Plots = [new PlanPlot(10, Personal, _january)],
            Lines = [new PlanLine(101, Personal, PlannedLineKind.Commitment, new Money(40m, "USD"), Schedule.Once(new DateOnly(2026, 6, 10))) { Shares = [new PlotShare(10, "GBP")] }],
            Rules = [new PlanRule(200, Personal, 10, AllotmentRuleKind.Needs, _january)]
        };

        var months = Projection.Run(plan);

        months.Should().OnlyContain(month => month.Pools[0].Plots[0].Spent == 0m && month.Pools[0].Plots[0].Received == 0m);
    }

    [Fact]
    public void AShareThatSaysAnotherCurrencyThanItsPlotsPool_IsRefused()
    {
        var plan = PersonalPlan(1) with
        {
            Plots = [new PlanPlot(10, Personal, _january)],
            Lines = [Commitment(101, 90m, Schedule.Monthly(new DateOnly(2027, 1, 12)), new PlotShare(10, "EUR"))]
        };

        var run = () => Projection.Run(plan);

        run.Should().Throw<ArgumentException>().WithMessage("*plot 10 says EUR*GBP*");
    }

    [Fact]
    public void TwoCurrenciesWithoutARate_AreRefused()
    {
        var plan = TwoPoolPlan(1) with
        {
            Rates = ExchangeRates.None,
            Plots = [new PlanPlot(20, House, _january)],
            Lines = [Salary(3000m)],
            Rules = [new PlanRule(200, Personal, 20, AllotmentRuleKind.Fixed, _january) { Amount = new Money(300m, "EUR") }]
        };

        var run = () => Projection.Run(plan);

        run.Should().Throw<MissingRateException>().Which.Currency.Should().Be("GBP");
    }

    [Fact]
    public void NoMonthsAskedFor_GivesNone_AndAPlanWithNothingInItGivesEmptyMonths()
    {
        Projection.Run(new Plan { FirstMonth = _january, Months = 0 }).Should().BeEmpty();
        Projection.Run(new Plan { FirstMonth = _january, Months = 2 }).Should().HaveCount(2).And.OnlyContain(month => month.Pools.Count == 0);
    }

    private static Plan PersonalPlan(int months) => new()
    {
        FirstMonth = _january,
        Months = months,
        Pools = [new PlanPool(Personal, "GBP", _january)]
    };

    private static Plan TwoPoolPlan(int months) => new()
    {
        FirstMonth = _january,
        Months = months,
        Pools = [new PlanPool(Personal, "GBP", _january), new PlanPool(House, "EUR", _january)],
        Rates = _rates
    };

    private static PlanLine Salary(decimal amount) => Income(100, amount, Schedule.Monthly(new DateOnly(2027, 1, 28)));

    private static PlanLine Income(int id, decimal amount, Schedule schedule) =>
        new(id, Personal, PlannedLineKind.Income, new Money(amount, "GBP"), schedule);

    private static PlanLine Commitment(int id, decimal amount, Schedule schedule, params PlotShare[] shares) =>
        new(id, Personal, PlannedLineKind.Commitment, new Money(amount, "GBP"), schedule) { Shares = shares };
}