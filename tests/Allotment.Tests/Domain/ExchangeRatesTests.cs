namespace Allotment.Tests.Domain;

public class ExchangeRatesTests
{
    // Made-up rates: one euro buys 0.80 pounds, 1.20 dollars or 160 yen.
    private static readonly ExchangeRates _rates = new(new Dictionary<string, decimal> { ["GBP"] = 0.8m, ["USD"] = 1.2m, ["JPY"] = 160m });

    [Fact]
    public void AnAmount_IsConvertedThroughTheEuro()
    {
        _rates.Convert(300m, "EUR", "GBP").Should().Be(240m);
        _rates.Convert(100m, "GBP", "EUR").Should().Be(125m);
        _rates.Convert(100m, "GBP", "USD").Should().Be(150m);
    }

    [Fact]
    public void ARate_IsWhatOneUnitBuysOfTheOther_AndIsNotRounded()
    {
        _rates.Rate("EUR", "GBP").Should().Be(0.8m);
        _rates.Rate("GBP", "EUR").Should().Be(1.25m);
        _rates.Rate("GBP", "USD").Should().Be(1.5m);
        _rates.Rate("USD", "JPY").Should().BeApproximately(133.3333m, 0.0001m);
        ExchangeRates.None.Rate("CHF", "CHF").Should().Be(1m);

        var missing = () => _rates.Rate("EUR", "CHF");

        missing.Should().Throw<MissingRateException>().Which.Currency.Should().Be("CHF");
    }

    [Fact]
    public void TheResult_IsRoundedToTheDecimalsOfTheCurrencyItIsIn()
    {
        _rates.Convert(10.55m, "EUR", "JPY").Should().Be(1688m);
        _rates.Convert(10m, "USD", "GBP").Should().Be(6.67m);
    }

    [Fact]
    public void AnAmountInTheSameCurrency_NeedsNoRate()
    {
        ExchangeRates.None.Convert(12.345m, "CHF", "CHF").Should().Be(12.345m);
    }

    [Fact]
    public void ACurrencyWithNoRate_IsNamedInTheError()
    {
        var convert = () => _rates.Convert(100m, "GBP", "SEK");

        convert.Should().Throw<MissingRateException>().Which.Currency.Should().Be("SEK");
    }

    [Fact]
    public void ARateOfZero_IsRefused()
    {
        var create = () => new ExchangeRates(new Dictionary<string, decimal> { ["GBP"] = 0m });

        create.Should().Throw<ArgumentException>();
    }
}