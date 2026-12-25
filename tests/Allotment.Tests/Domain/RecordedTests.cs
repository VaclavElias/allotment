using Allotment.Domain.Records;

namespace Allotment.Tests.Domain;

public class RecordedTests
{
    private const int Food = 1;
    private const int Bills = 2;
    private const int Fun = 3;

    private static readonly Account _current = new() { Id = 1, Name = "Current", Currency = "GBP" };
    private static readonly Account _abroad = new() { Id = 2, Name = "Abroad", Currency = "EUR" };
    private static readonly ExchangeRates _rates = new(new Dictionary<string, decimal> { ["GBP"] = 0.8m });

    [Fact]
    public void AMonthsRecords_AreAddedUpByWhatEachWasSaidToBe()
    {
        var salary = Line(10, PlannedLineKind.Income);
        var energy = Line(11, PlannedLineKind.Commitment, (Bills, 2), (Food, 1));
        Record[] records =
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
        month.Sums.Incomes.Should().Equal(new RecordedAmount(10, 2400m));
        month.Sums.OtherIncome.Should().Be(10.62m);
        month.Sums.Plots.Should().Equal(new RecordedAmount(Food, 33.33m + 23.83m - 4.34m), new RecordedAmount(Bills, 66.67m), new RecordedAmount(Fun, 12.99m));
        month.Sums.Should().BeEquivalentTo(new { NoPlot = 0m, UnexplainedIn = 7m, UnexplainedOut = 8.50m, TransferredIn = 50m, TransferredOut = 300m, Records = 10, Unexplained = 2 });
        month.Sums.CameIn.Should().Be(2400m + 10.62m + 7m);
        month.Sums.WentOut.Should().Be(100m + 23.83m - 4.34m + 12.99m + 8.50m);
        month.Sums.Moved.Should().Be(-250m);
        month.Sums.Change.Should().Be(records.Sum(record => record.Amount), "the accounts hold more by what all the records add up to");
    }

    [Fact]
    public void TheMonths_AreTheOnesWithARecord_TheEarliestFirst_AndAddUpToAYear()
    {
        Record[] records =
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
        months[1].Sums.Plots.Should().Equal(new RecordedAmount(Food, 30m), new RecordedAmount(Fun, -45m));
        months[1].Sums.CameIn.Should().Be(2445m, "what a plot got back beyond what went out of it came in");
        year.Plots.Should().Equal(new RecordedAmount(Food, 50m), new RecordedAmount(Fun, -5m));
        year.Should().BeEquivalentTo(new { OtherIncome = 2400m, CameIn = 2405m, WentOut = 50m, Change = 2355m, Records = 5 });
        RecordedSums.Of([]).Should().BeEquivalentTo(RecordedSums.None);
    }

    [Fact]
    public void ARecordOfAnAccountInAnotherCurrency_IsConvertedOnItsOwn_AndThenDivided()
    {
        Record[] records =
        [
            Given(new DateOnly(2027, 1, 12), -10m, _abroad, (Food, 1), (Bills, 1), (Fun, 1)),
            Given(new DateOnly(2027, 1, 13), -8m, _current, (Food, 1))
        ];

        var sums = Recorded.ByMonth(records, "GBP", _rates).Single().Sums;
        var withNoRate = () => Recorded.ByMonth(records, "USD", _rates);

        sums.Plots.Should().Equal(new RecordedAmount(Food, 2.67m + 8m), new RecordedAmount(Bills, 2.67m), new RecordedAmount(Fun, 2.66m));
        sums.WentOut.Should().Be(16m, "ten euros are eight pounds, and the three parts add up to them");
        withNoRate.Should().Throw<MissingRateException>().Which.Currency.Should().Be("USD");
    }

    [Fact]
    public void ACommitmentWithNoPlot_IsCountedByItself_AndARecordWithoutItsLineOrItsPlots_IsNotExplained()
    {
        var subscription = Line(12, PlannedLineKind.Commitment);
        var lost = Of(new DateOnly(2027, 1, 9), -5m, RecordExplanation.Line);
        var bare = Of(new DateOnly(2027, 1, 10), -6m, RecordExplanation.Plots);
        lost.PlannedLineId = 99;

        var sums = Recorded.ByMonth([Of(new DateOnly(2027, 1, 8), -9.99m, RecordExplanation.Line, subscription), lost, bare], "GBP", ExchangeRates.None).Single().Sums;

        sums.Should().BeEquivalentTo(new { NoPlot = 9.99m, UnexplainedOut = 11m, Unexplained = 2, WentOut = 20.99m });
        sums.Plots.Should().BeEmpty();
    }

    private static PlannedLine Line(int id, PlannedLineKind kind, params (int PlotId, decimal Parts)[] shares)
    {
        var line = new PlannedLine { Id = id, Kind = kind, Name = "A made-up line", Amount = 100m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 20), IntervalMonths = 1 };
        line.Shares.AddRange(shares.Select(share => new PlannedLineShare { PlannedLineId = id, PlotId = share.PlotId, Parts = share.Parts }));

        return line;
    }

    private static Record Of(DateOnly date, decimal amount, RecordExplanation explanation, PlannedLine? line = null) =>
        new() { Account = _current, Date = date, Description = "A MADE-UP ROW", Amount = amount, Explanation = explanation, Line = line, PlannedLineId = line?.Id };

    private static Record Given(DateOnly date, decimal amount, params (int PlotId, decimal Parts)[] shares) => Given(date, amount, _current, shares);

    private static Record Given(DateOnly date, decimal amount, Account account, params (int PlotId, decimal Parts)[] shares)
    {
        var record = new Record { Account = account, Date = date, Description = "A MADE-UP ROW", Amount = amount, Explanation = RecordExplanation.Plots };
        record.Shares.AddRange(shares.Select(share => new RecordShare { PlotId = share.PlotId, Parts = share.Parts }));

        return record;
    }
}