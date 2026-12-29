namespace Allotment.Tests.Core;

/// <summary>
/// What the map of a pool is told is wrong: the plots that go below nothing in the months ahead, and the
/// commitments paid more than their plan in a month that is over. Every figure is made up.
/// </summary>
public class MapConcernsTests
{
    private const int Food = 20;
    private const int Bills = 21;
    private const int Rent = 30;
    private const int Internet = 31;
    private const int Insurance = 32;

    private static readonly Month _march = new(2027, 3);
    private static readonly RatesInUse _rates = new(ExchangeRates.None, null, []);

    private static readonly PoolSummary _pool = new()
    {
        Id = 1,
        Name = "Everyday",
        Currency = "GBP",
        StartsOn = new Month(2027, 1),
        Role = PoolRole.Owner
    };

    [Fact]
    public void APlotThatGoesBelowNothing_IsNamedWithTheFirstMonthItDoes()
    {
        var ahead = Projection(
            Planned(_march.AddMonths(1), Plot(Food, 40m), Plot(Bills, 10m)),
            Planned(_march.AddMonths(2), Plot(Food, -15m), Plot(Bills, 0m)),
            Planned(_march.AddMonths(3), Plot(Food, -60m), Plot(Bills, -5m)));

        var concerns = MapConcerns.Of(ahead, null, null, _march);

        concerns.ShortPlots.Should().BeEquivalentTo(new Dictionary<int, Month> { [Food] = _march.AddMonths(2), [Bills] = _march.AddMonths(3) });
        concerns.OverLines.Should().BeEmpty("nothing is known of the month that is over");
    }

    [Fact]
    public void ACommitmentPaidMoreThanItsPlan_IsNamed_AndOneThePlanHadNotInTheMonthIsNot()
    {
        // The insurance is shared by two plots, and its parts are one plan.
        var planned = Projection(Planned(_march, Plot(Bills, 0m, (Rent, 900m), (Internet, 30m), (Insurance, 40m)), Plot(Food, 0m, (Insurance, 20m))));
        var recorded = Recorded(_march, (Rent, 900m), (Internet, 34.50m), (Insurance, 60m), (99, 120m));

        var concerns = MapConcerns.Of(null, planned, recorded, _march);

        concerns.OverLines.Should().BeEquivalentTo(new Dictionary<int, Month> { [Internet] = _march }, "what was paid as planned is not over, nor what the plan had not in the month");
        concerns.ShortPlots.Should().BeEmpty();
    }

    [Fact]
    public void WithNoPlanOfTheMonth_OrARateMissing_NoCommitmentIsNamed()
    {
        var planned = Projection(Planned(_march, Plot(Bills, 0m, (Internet, 30m))));
        var recorded = Recorded(_march, (Internet, 50m));

        MapConcerns.Of(null, Projection(Planned(_march.AddMonths(1), Plot(Bills, 0m, (Internet, 30m)))), recorded, _march).OverLines.Should().BeEmpty("the pool starts after the month");
        MapConcerns.Of(null, planned, recorded with { MissingRate = "EUR" }, _march).OverLines.Should().BeEmpty();
        MapConcerns.Of(null, planned, null, _march).OverLines.Should().BeEmpty();
        MapConcerns.Of(null, null, null, _march).Should().BeEquivalentTo(MapConcerns.None);
    }

    private static PoolProjection Projection(params Monthly<ProjectedPool>[] months) => new(_pool, months, _rates);

    private static Monthly<ProjectedPool> Planned(Month month, params ProjectedPlot[] plots) => new(month, new ProjectedPool(1, 0m, 0m, 0m, [], [], plots));

    // A plot with what it holds at the month's end and the shares of the commitments that go out of it.
    private static ProjectedPlot Plot(int plotId, decimal balance, params (int LineId, decimal Amount)[] commitments) =>
        new(plotId, 0m, 0m, balance, [], [.. commitments.Select(line => new ProjectedLine(line.LineId, new DateOnly(2027, 3, 1), line.Amount))]);

    // The records of one month, as what the payments of each commitment came to.
    private static PoolRecorded Recorded(Month month, params (int LineId, decimal Paid)[] commitments)
    {
        var sums = RecordedSums.None with { Commitments = [.. commitments.Select(line => new ById<decimal>(line.LineId, line.Paid))] };

        return new PoolRecorded("GBP", [new Monthly<RecordedSums>(month, sums)], new Dictionary<int, string>(), [], month, month, _rates, []);
    }
}