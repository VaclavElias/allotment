namespace Allotment.Tests.Core;

public class CurrenciesTests
{
    [Fact]
    public void TheEuroAndThePound_AreOffered_AndAMadeUpCodeIsNot()
    {
        Currencies.IsKnown("EUR").Should().BeTrue();
        Currencies.IsKnown("GBP").Should().BeTrue();
        Currencies.IsKnown("XXX").Should().BeFalse();
        Currencies.IsKnown(null).Should().BeFalse();
        Currencies.Codes.Should().BeInAscendingOrder(StringComparer.Ordinal).And.HaveCount(30);
    }

    [Fact]
    public void ACurrencyThatIsNotOffered_IsRefusedWithASentence_AndOneThatIsOfferedIsNot()
    {
        Currencies.Refusal("EUR").Should().BeNull();
        Currencies.Refusal("XXX").Should().Match("*'XXX' is not a currency Allotment offers*");
        Currencies.Refusal("gbp").Should().Match("*'gbp' is not a currency*", "a code is written in capitals");
        Currencies.Refusal(null).Should().Match("*is not a currency*");
    }

    [Fact]
    public void AnAmount_IsRoundedToItsCurrencysDecimals_AHalfAwayFromZero()
    {
        Currencies.Round(10.125m, "GBP").Should().Be(10.13m);
        Currencies.Round(-10.125m, "GBP").Should().Be(-10.13m);
        Currencies.Round(1688.5m, "JPY").Should().Be(1689m);
    }

    [Fact]
    public void ACurrencyThatIsNotOffered_HasNoDecimals()
    {
        var ask = () => Currencies.DecimalsOf("XXX");

        ask.Should().Throw<ArgumentException>().WithMessage("*XXX*");
    }
}