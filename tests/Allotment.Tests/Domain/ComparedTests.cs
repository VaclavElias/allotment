using Allotment.Domain.Planning;
using Allotment.Domain.Records;

namespace Allotment.Tests.Domain;

public class ComparedTests
{
    private const int Food = 1;
    private const int Bills = 2;
    private const int Theirs = 9;

    private static readonly Month _january = new(2027, 1);

    [Fact]
    public void AMonthOfThePlan_IsSetBesideItsRecords_AndTheRowsAddUpToWhatWentOut()
    {
        var planned = new Dictionary<Month, ProjectedPool> { [_january] = Planned(2400m, (Food, 400m), (Bills, 35m)) };
        RecordedMonth[] recorded =
        [
            new(_january, RecordedSums.None with
            {
                Incomes = [new RecordedAmount(10, 2400m)],
                OtherIncome = 10m,
                Plots = [new RecordedAmount(Food, 412.50m), new RecordedAmount(Theirs, 20m)],
                NoPlot = 5m,
                UnexplainedIn = 7m,
                UnexplainedOut = 8.50m,
                TransferredIn = 50m,
                TransferredOut = 300m
            })
        ];

        var month = Compared.ByMonth(_january, _january, [Food, Bills], planned, recorded).Should().ContainSingle().Which;

        month.Month.Should().Be(_january);
        month.Sums.CameIn.Should().Be(new ComparedAmount(2400m, 2417m));
        month.Sums.Plots.Should().Equal(new ComparedPlot(Food, new ComparedAmount(400m, 412.50m)), new ComparedPlot(Bills, new ComparedAmount(35m, 0m)));
        month.Sums.Elsewhere.Should().Be(25m, "a plot of another pool and a commitment with no plot");
        month.Sums.Unexplained.Should().Be(8.50m);
        month.Sums.WentOut.Should().Be(new ComparedAmount(435m, 446m));
        month.Sums.Left.Should().Be(new ComparedAmount(1965m, 1971m));
        month.Sums.Moved.Should().Be(-250m, "a transfer is neither income nor spending");
        month.Sums.Of(Food).IsOver.Should().BeTrue();
        month.Sums.Of(Bills).IsShort.Should().BeTrue();
        month.Sums.CameIn.IsShort.Should().BeFalse();
    }

    [Fact]
    public void AMonthWithNoPlan_HasTheRecordsAlone_AMonthWithNoRecordHasThePlan_AndTheMonthsAddUp()
    {
        var february = _january.AddMonths(1);
        var march = _january.AddMonths(2);
        var planned = new Dictionary<Month, ProjectedPool> { [february] = Planned(100m, (Food, 40m)), [march] = Planned(100m, (Food, 40m)) };
        RecordedMonth[] recorded =
        [
            new(_january, RecordedSums.None with { Plots = [new RecordedAmount(Food, 30m)] }),
            new(february, RecordedSums.None with { Plots = [new RecordedAmount(Food, -5m)], OtherIncome = 90m })
        ];

        var months = Compared.ByMonth(_january, march, [Food, Bills], planned, recorded);
        var total = ComparedSums.Of(months.Select(month => month.Sums));
        var backwards = () => Compared.ByMonth(march, _january, [Food], planned, recorded);

        months.Select(month => month.Month).Should().Equal(_january, february, march);
        months.Select(month => month.Sums.Of(Food)).Should().Equal(new ComparedAmount(null, 30m), new ComparedAmount(40m, -5m), new ComparedAmount(40m, 0m));
        months[0].Sums.CameIn.Planned.Should().BeNull("the plan says nothing of a month before it starts");
        months.Select(month => month.Sums.IsPlanned).Should().Equal(false, true, true);
        months[0].Sums.Of(Food).IsOver.Should().BeFalse("nothing was planned to be over");
        months[1].Sums.Of(Bills).Should().Be(new ComparedAmount(null, 0m), "the plot is not in the plan's month");
        months[1].Sums.Of(Bills).IsNone.Should().BeTrue();
        months[1].Sums.WentOut.Should().Be(new ComparedAmount(40m, -5m), "more came back into the plot than went out of it");
        months[2].Sums.WentOut.Should().Be(new ComparedAmount(40m, 0m));

        total.Of(Food).Should().Be(new ComparedAmount(80m, 25m));
        total.CameIn.Should().Be(new ComparedAmount(200m, 90m));
        total.WentOut.Should().Be(new ComparedAmount(80m, 25m));
        total.Left.Should().Be(new ComparedAmount(120m, 65m));
        ComparedAmount.Of([]).Should().Be(new ComparedAmount(null, 0m));
        ComparedSums.Of([]).Left.Should().Be(new ComparedAmount(null, 0m));
        backwards.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void EachIncome_HasWhatItsLineSaid_AndWhatTheRecordsSay_AndWithTheOtherIncomeTheyAddUpToWhatCameIn()
    {
        var february = _january.AddMonths(1);
        var planned = new Dictionary<Month, ProjectedPool>
        {
            [february] = new(1, 2900m, 0, 0, [new ProjectedLine(10, new DateOnly(2027, 2, 1), 1200m), new ProjectedLine(10, new DateOnly(2027, 2, 15), 1200m), new ProjectedLine(11, new DateOnly(2027, 2, 20), 500m)], [], [])
        };
        RecordedMonth[] recorded =
        [
            new(_january, RecordedSums.None with { Incomes = [new RecordedAmount(10, 100m)] }),
            new(february, RecordedSums.None with { Incomes = [new RecordedAmount(10, 2450m), new RecordedAmount(12, 80m)], OtherIncome = 10m, UnexplainedIn = 7m })
        ];

        var months = Compared.ByMonth(_january, february, [], planned, recorded);

        months[0].Sums.Incomes.Should().Equal(new ComparedLine(10, new ComparedAmount(null, 100m)));
        months[1].Sums.Incomes.Should().Equal(
            new ComparedLine(10, new ComparedAmount(2400m, 2450m)),
            new ComparedLine(11, new ComparedAmount(500m, 0m)),
            new ComparedLine(12, new ComparedAmount(0m, 80m)));
        months[1].Sums.OtherIncome.Should().Be(17m, "what was said to be income of no line, and money in nobody said anything of");
        months[1].Sums.CameIn.Should().Be(new ComparedAmount(2900m, 2547m));
        months[1].Sums.OfIncome(11).IsShort.Should().BeTrue();
        months[1].Sums.OfIncome(99).Should().Be(default(ComparedAmount));

        var total = ComparedSums.Of(months.Select(month => month.Sums));

        total.OfIncome(10).Should().Be(new ComparedAmount(2400m, 2550m), "the month before the plan has the records alone");
        total.OfIncome(12).Should().Be(new ComparedAmount(0m, 80m));
        total.OtherIncome.Should().Be(17m);
        (total.Incomes.Sum(income => income.Amount.Real) + total.OtherIncome).Should().Be(total.CameIn.Real);
    }

    [Fact]
    public void APlot_HasEachCommitmentOfItsOwn_AndWhatWentOutWithNone_WhichAddUpToWhatWentOutOfIt()
    {
        var december = _january.AddMonths(-1);
        var february = _january.AddMonths(1);
        var account = new Account { Id = 1, Name = "Current", Currency = "GBP" };
        var water = new PlannedLine { Id = 20, Kind = PlannedLineKind.Commitment, Name = "Water", Amount = 30m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 10), IntervalMonths = 1 };
        water.Shares.AddRange([new PlannedLineShare { PlotId = Bills, Parts = 1 }, new PlannedLineShare { PlotId = Food, Parts = 2 }]);

        Record Given(DateOnly date, decimal amount, int plotId)
        {
            var record = new Record { Date = date, Description = "A MADE-UP SHOP", Amount = amount, Account = account, Explanation = RecordExplanation.Plots };
            record.Shares.Add(new RecordShare { PlotId = plotId });

            return record;
        }

        Record[] records =
        [
            Given(new DateOnly(2026, 12, 28), -4m, Bills),
            new() { Date = new DateOnly(2027, 1, 10), Description = "A MADE-UP WATERWORKS", Amount = -30m, Account = account, Explanation = RecordExplanation.Line, Line = water },
            Given(new DateOnly(2027, 1, 15), -9m, Bills),
            Given(new DateOnly(2027, 1, 20), 3m, Bills),
            Given(new DateOnly(2027, 1, 22), -50m, Food),
            new() { Date = new DateOnly(2027, 2, 1), Description = "RIVER CAFE", Amount = -12m, Account = account }
        ];
        var plan = new ProjectedPlot(Bills, 0, 10m, 0, [], [new ProjectedLine(20, new DateOnly(2027, 1, 10), 10m)]);
        var planned = new Dictionary<Month, ProjectedPlot> { [_january] = plan, [february] = plan };

        var recorded = Recorded.OfPlot(records, Bills, "GBP", ExchangeRates.None);
        var months = Compared.PlotByMonth(december, february, planned, recorded);

        recorded.Select(month => month.Month).Should().Equal([december, _january], "no record touches the plot in February");
        months[0].Sums.Should().BeEquivalentTo(new ComparedPlotSums([], 4m, new ComparedAmount(null, 4m)), "before the plot starts there are the records alone");
        months[1].Sums.Lines.Should().Equal(new ComparedLine(20, new ComparedAmount(10m, 10m)));
        months[1].Sums.Other.Should().Be(6m, "what came back is taken off");
        months[1].Sums.WentOut.Should().Be(new ComparedAmount(10m, 16m), "the plot's third of the bill and what it was given");
        months[2].Sums.Should().BeEquivalentTo(new ComparedPlotSums([new ComparedLine(20, new ComparedAmount(10m, 0m))], 0m, new ComparedAmount(10m, 0m)));

        var total = ComparedPlotSums.Of(months.Select(month => month.Sums));

        total.OfLine(20).Should().Be(new ComparedAmount(20m, 10m));
        total.Other.Should().Be(10m);
        total.WentOut.Should().Be(new ComparedAmount(20m, 20m));
        total.IsPlanned.Should().BeTrue();
    }

    // A pool as the plan has it in a month: what comes in, and what the commitments of each plot take.
    private static ProjectedPool Planned(decimal income, params (int PlotId, decimal Spent)[] plots) =>
        new(1, income, 0, 0, [], [], [.. plots.Select(plot => new ProjectedPlot(plot.PlotId, 0, plot.Spent, 0, [], []))]);
}