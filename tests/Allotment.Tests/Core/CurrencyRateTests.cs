using System.Globalization;

namespace Allotment.Tests.Core;

/// <summary>
/// What is known of a currency's rate for one user. Every rate is made up.
/// </summary>
public class CurrencyRateTests
{
    [Fact]
    public void TheRateInUse_IsThePlanningRate_WhereOneIsSet()
    {
        new CurrencyRate("GBP", 0.8m, new DateOnly(2027, 1, 4), 0.9m).InUse.Should().Be(0.9m);
        new CurrencyRate("GBP", 0.8m, new DateOnly(2027, 1, 4), null).InUse.Should().Be(0.8m);
        new CurrencyRate("GBP", null, null, null).InUse.Should().BeNull();
    }

    [Theory]
    [InlineData("0.90000000", "0.9")]
    [InlineData("0.83609000", "0.83609")]
    [InlineData("160.00000000", "160")]
    [InlineData("0.12345678", "0.12345678")]
    [InlineData("1.5", "1.5")]
    public void TheRateABoxStartsWith_HasEveryDecimal_AndNoneOfTheNoughtsTheColumnEndsItWith(string stored, string shown)
    {
        var rate = new CurrencyRate("GBP", null, null, decimal.Parse(stored, CultureInfo.InvariantCulture));

        rate.InUseTrimmed.Should().Be(rate.InUse, "it is the same rate");
        rate.InUseTrimmed?.ToString(CultureInfo.InvariantCulture).Should().Be(shown);
    }

    [Fact]
    public void WithNoRate_ABoxStartsEmpty()
    {
        new CurrencyRate("GBP", null, null, null).InUseTrimmed.Should().BeNull();
    }
}