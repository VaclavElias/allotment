namespace Allotment.Tests.Core;

/// <summary>
/// The months ahead as a pool's page holds them: the same ones are handed to the tabs until the months or
/// the currency change.
/// </summary>
public class PoolMonthsAheadTests
{
    private static readonly PoolSummary _pool = new()
    {
        Id = 1,
        Name = "Everyday",
        Currency = "EUR",
        Colour = Colour.Leaf,
        StartsOn = new Month(2027, 1),
        Role = PoolRole.Owner
    };

    // A made-up rate: one euro buys 0.80 pounds.
    private static readonly RatesInUse _rates = new(new ExchangeRates(new Dictionary<string, decimal> { ["GBP"] = 0.8m }), null, []);

    [Fact]
    public void WithNoMonths_NothingIsShown_AndNoneAreThere()
    {
        var ahead = new PoolMonthsAhead();

        ahead.ShowIn("GBP");

        ahead.AsRead.Should().BeNull();
        ahead.Shown.Should().BeNull();
        ahead.IsOf(12).Should().BeFalse();
    }

    [Fact]
    public void InThePoolsOwnCurrency_TheMonthsAreShownAsTheyWereRead()
    {
        var ahead = new PoolMonthsAhead();
        var read = new PoolProjection(_pool, [], _rates);

        ahead.Take(read, 12, null);

        ahead.Shown.Should().BeSameAs(read);
        ahead.IsOf(12).Should().BeTrue();
        ahead.IsOf(24).Should().BeFalse("another length is another load");
    }

    [Fact]
    public void InAnotherCurrency_TheSameMonthsAreHandedOver_UntilTheMonthsOrTheCurrencyChange()
    {
        var ahead = new PoolMonthsAhead();
        var read = new PoolProjection(_pool, [], _rates);

        ahead.Take(read, 12, "GBP");
        var shown = ahead.Shown;

        shown.Should().NotBeNull();
        shown.Currency.Should().Be("GBP");
        shown.IsConverted.Should().BeTrue();

        ahead.ShowIn("GBP");
        ahead.Shown.Should().BeSameAs(shown, "the Flow tab loads its year anew for new months");

        ahead.Take(read, 12, "GBP");
        ahead.Shown.Should().BeSameAs(shown);

        ahead.Take(new PoolProjection(_pool, [], _rates), 12, "GBP");
        ahead.Shown.Should().NotBeSameAs(shown);

        ahead.ShowIn(null);
        ahead.Shown.Should().BeSameAs(ahead.AsRead);
    }

    [Fact]
    public void MonthsThatAreGivenUp_AreShownNoLonger()
    {
        var ahead = new PoolMonthsAhead();

        ahead.Take(new PoolProjection(_pool, [], _rates), 12, "GBP");
        ahead.Take(null, 12, "GBP");

        ahead.AsRead.Should().BeNull();
        ahead.Shown.Should().BeNull();
        ahead.IsOf(12).Should().BeFalse();
    }
}