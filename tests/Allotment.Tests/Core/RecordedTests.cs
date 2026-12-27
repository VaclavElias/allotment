namespace Allotment.Tests.Core;

public class RecordedTests
{
    private const int Food = 1;
    private const int Bills = 2;
    private const int Fun = 3;

    // The currencies of two made-up accounts: the one the records are in unless they say so, which is the
    // pool's and so its plots' too, and one abroad.
    private const string Current = "GBP";
    private const string Abroad = "EUR";

    private static readonly ExchangeRates _rates = new(new Dictionary<string, decimal> { ["GBP"] = 0.8m });

    [Fact]
    public void AMonthsRecords_AreAddedUpByWhatEachWasSaidToBe()
    {
        var salary = Line(10, PlannedLineKind.Income);
        var energy = Line(11, PlannedLineKind.Commitment, (Bills, 2), (Food, 1));
        CountedRecord[] records =
        [
            Of(new DateOnly(2027, 1, 25), 2400m, RecordExplanation.Line, salary),
            Of(new DateOnly(2027, 1, 26), 10.62m, RecordExplanation.Income),
            Of(new DateOnly(2027, 1, 20), -100m, RecordExplanation.Line, energy),
            Given(new DateOnly(2027, 1, 12), -23.83m, (Food, 1)),
            Given(new DateOnly(2027, 1, 13), -12.99m, (Fun, 1)),
            Given(new DateOnly(2027, 1, 14), 4.34m, (Food, 1)),
            Of(new DateOnly(2027, 1, 15), -8.50m, RecordExplanation.None),
            Of(new DateOnly(2027, 1, 16), 7m, RecordExplanation.None),
            Of(new DateOnly(2027, 1, 17), -300m, RecordExplanation.Transfer),
            Of(new DateOnly(2027, 1, 18), 50m, RecordExplanation.Transfer)
        ];

        var month = Recorded.ByMonth(records, "GBP", ExchangeRates.None).Should().ContainSingle().Which;

        month.Month.Should().Be(new Month(2027, 1));
        month.Sums.Incomes.Should().Equal(new ById<decimal>(10, 2400m));
        month.Sums.OtherIncome.Should().Be(10.62m);
        month.Sums.Plots.Should().Equal(new ById<decimal>(Food, 33.33m + 23.83m - 4.34m), new ById<decimal>(Bills, 66.67m), new ById<decimal>(Fun, 12.99m));
        month.Sums.Should().BeEquivalentTo(new { NoPlot = 0m, UnexplainedIn = 7m, UnexplainedOut = 8.50m, TransferredIn = 50m, TransferredOut = 300m, Records = 10, Unexplained = 2 });
        month.Sums.CameIn.Should().Be(2400m + 10.62m + 7m);
        month.Sums.WentOut.Should().Be(100m + 23.83m - 4.34m + 12.99m + 8.50m);
        month.Sums.Moved.Should().Be(-250m);
        month.Sums.Change.Should().Be(records.Sum(record => record.Amount.Amount), "the accounts hold more by what all the records add up to");
    }

    [Fact]
    public void TheMonths_AreTheOnesWithARecord_TheEarliestFirst_AndAddUpToAYear()
    {
        CountedRecord[] records =
        [
            Given(new DateOnly(2027, 3, 2), -30m, (Food, 1)),
            Given(new DateOnly(2027, 1, 31), -20m, (Food, 1)),
            Given(new DateOnly(2027, 3, 1), 45m, (Fun, 1)),
            Given(new DateOnly(2027, 1, 1), -40m, (Fun, 1)),
            Of(new DateOnly(2027, 3, 5), 2400m, RecordExplanation.Income)
        ];

        var months = Recorded.ByMonth(records, "GBP", ExchangeRates.None);
        var year = RecordedSums.Of(months.Select(month => month.Sums));

        months.Select(month => month.Month).Should().Equal(new Month(2027, 1), new Month(2027, 3));
        months[0].Sums.Should().BeEquivalentTo(new { CameIn = 0m, WentOut = 60m, Records = 2 });
        months[1].Sums.Plots.Should().Equal(new ById<decimal>(Food, 30m), new ById<decimal>(Fun, -45m));
        months[1].Sums.CameIn.Should().Be(2445m, "what a plot got back beyond what went out of it came in");
        year.Plots.Should().Equal(new ById<decimal>(Food, 50m), new ById<decimal>(Fun, -5m));
        year.Should().BeEquivalentTo(new { OtherIncome = 2400m, CameIn = 2405m, WentOut = 50m, Change = 2355m, Records = 5 });
        RecordedSums.Of([]).Should().BeEquivalentTo(RecordedSums.None);
    }

    [Fact]
    public void ARecordOfAnAccountInAnotherCurrency_IsConvertedOnItsOwn_AndThenDivided()
    {
        CountedRecord[] records =
        [
            Given(new DateOnly(2027, 1, 12), -10m, Abroad, (Food, 1), (Bills, 1), (Fun, 1)),
            Given(new DateOnly(2027, 1, 13), -8m, Current, (Food, 1))
        ];

        var sums = Recorded.ByMonth(records, "GBP", _rates).Single().Sums;
        var withNoRate = () => Recorded.ByMonth(records, "USD", _rates);

        sums.Plots.Should().Equal(new ById<decimal>(Food, 2.67m + 8m), new ById<decimal>(Bills, 2.67m), new ById<decimal>(Fun, 2.66m));
        sums.WentOut.Should().Be(16m, "ten euros are eight pounds, and the three parts add up to them");
        withNoRate.Should().Throw<MissingRateException>().Which.Currency.Should().Be("USD");
    }

    [Fact]
    public void AnAmountDividedIntoMorePlotsThanItHasCents_WentOutWhole_AndNothingOfItCameIn()
    {
        var shared = Line(13, PlannedLineKind.Commitment, (1, 1), (2, 1), (3, 1), (4, 1), (5, 1));

        var sums = Recorded.ByMonth([Of(new DateOnly(2027, 1, 10), -0.03m, RecordExplanation.Line, shared)], "GBP", ExchangeRates.None).Single().Sums;

        sums.Plots.Select(plot => plot.Amount).Should().Equal(0.01m, 0.01m, 0.01m, 0m, 0m);
        (sums.CameIn, sums.WentOut).Should().Be((0m, 0.03m));
    }

    [Fact]
    public void WhatAPaymentTakesOutOfAPlot_IsWhatThePlanSaysOfTheCommitment_InThePlotsOwnCurrency()
    {
        var january = new Month(2027, 1);
        var day = new DateOnly(2027, 1, 10);

        // Five cents of a euro between five plots of a pool in pounds, at 1.6: eight pence.
        var atSixteen = new ExchangeRates(new Dictionary<string, decimal> { ["GBP"] = 1.6m });
        PlotShare[] five = [.. Enumerable.Range(1, 5).Select(plot => new PlotShare(plot, "GBP"))];
        var inPounds = new Plan
        {
            FirstMonth = january,
            Months = 1,
            Pools = [new PlanPool(1, "GBP", january)],
            Plots = [.. five.Select(share => new PlanPlot(share.PlotId, 1, january))],
            Lines = [new PlanLine(20, 1, PlannedLineKind.Commitment, new Money(0.05m, "EUR"), Schedule.Once(day)) { Shares = five }],
            Rates = atSixteen
        };
        var paidInPounds = new CountedRecord(day, new Money(-0.05m, "EUR"), RecordExplanation.Line) { Line = new CountedLine(20, PlannedLineKind.Commitment, five) };

        var planned = Projection.Run(inPounds)[0].Pools[0].Plots.Select(plot => plot.Spent);
        var real = Recorded.ByMonth([paidInPounds], "GBP", atSixteen)[0].Sums.Plots.Select(plot => plot.Amount);

        planned.Should().Equal(0.02m, 0.02m, 0.02m, 0.02m, 0m);
        real.Should().Equal(planned);

        // Four cents between a plot of a pool in euros and a plot of a pool in pounds, at 0.80.
        PlotShare[] two = [new PlotShare(1, "EUR"), new PlotShare(2, "GBP")];
        var inBoth = new Plan
        {
            FirstMonth = january,
            Months = 1,
            Pools = [new PlanPool(1, "EUR", january), new PlanPool(2, "GBP", january)],
            Plots = [new PlanPlot(1, 1, january), new PlanPlot(2, 2, january)],
            Lines = [new PlanLine(20, 1, PlannedLineKind.Commitment, new Money(0.04m, "EUR"), Schedule.Once(day)) { Shares = two }],
            Rates = _rates
        };
        CountedRecord[] paidInBoth = [new(day, new Money(-0.04m, "EUR"), RecordExplanation.Line) { Line = new CountedLine(20, PlannedLineKind.Commitment, two) }];

        var month = Projection.Run(inBoth)[0];

        (month.Pools[0].Plots[0].Spent, month.Pools[1].Plots[0].Spent).Should().Be((0.02m, 0.02m));
        Recorded.OfPlot(paidInBoth, 1, "EUR", _rates)[0].Sums.Lines[0].Amount.Should().Be(0.02m);
        Recorded.OfPlot(paidInBoth, 2, "GBP", _rates)[0].Sums.Lines[0].Amount.Should().Be(0.02m);

        // The sums of a pool add up to its records. Of the pool in euros they are the four cents the bank
        // said. Of a pool in pounds they are the three pence those are, of which the plot in pounds has its
        // two and the other plot the one that is left.
        Recorded.ByMonth(paidInBoth, "EUR", _rates)[0].Sums.Plots.Select(plot => plot.Amount).Should().Equal(0.02m, 0.02m);
        Recorded.ByMonth(paidInBoth, "GBP", _rates)[0].Sums.Plots.Select(plot => plot.Amount).Should().Equal(0.01m, 0.02m);

        // The pool in euros looked at in pounds: each part is converted on its own, as the plan's is, so the
        // two say four pence of a payment of three. A converted view can differ so.
        var converted = Recorded.ByMonth(paidInBoth, "EUR", _rates, shownIn: "GBP")[0].Sums;

        converted.Plots.Select(plot => plot.Amount).Should().Equal(0.02m, 0.02m);
        month.Pools[0].In(_rates, "EUR", "GBP").Plots[0].Spent.Should().Be(0.02m);
    }

    [Fact]
    public void ACommitmentWithNoPlot_IsCountedByItself_AndARecordWithoutItsLineOrItsPlots_IsNotExplained()
    {
        var subscription = Line(12, PlannedLineKind.Commitment);
        var lost = Of(new DateOnly(2027, 1, 9), -5m, RecordExplanation.Line);
        var bare = Of(new DateOnly(2027, 1, 10), -6m, RecordExplanation.Plots);

        var sums = Recorded.ByMonth([Of(new DateOnly(2027, 1, 8), -9.99m, RecordExplanation.Line, subscription), lost, bare], "GBP", ExchangeRates.None).Single().Sums;

        sums.Should().BeEquivalentTo(new { NoPlot = 9.99m, UnexplainedOut = 11m, Unexplained = 2, WentOut = 20.99m });
        sums.Plots.Should().BeEmpty();
    }

    private static CountedLine Line(int id, PlannedLineKind kind, params (int PlotId, decimal Parts)[] shares) =>
        new(id, kind, [.. shares.Select(share => new PlotShare(share.PlotId, Current, share.Parts))]);

    // A record said to be something with no plots of its own: one that pays a line comes with it, and one
    // whose line is gone comes without.
    private static CountedRecord Of(DateOnly date, decimal amount, RecordExplanation explanation, CountedLine? line = null) =>
        new(date, new Money(amount, Current), explanation) { Line = line };

    private static CountedRecord Given(DateOnly date, decimal amount, params (int PlotId, decimal Parts)[] shares) => Given(date, amount, Current, shares);

    private static CountedRecord Given(DateOnly date, decimal amount, string currency, params (int PlotId, decimal Parts)[] shares) =>
        new(date, new Money(amount, currency), RecordExplanation.Plots) { Shares = [.. shares.Select(share => new PlotShare(share.PlotId, Current, share.Parts))] };
}