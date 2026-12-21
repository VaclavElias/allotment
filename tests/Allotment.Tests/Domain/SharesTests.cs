namespace Allotment.Tests.Domain;

public class SharesTests
{
    [Fact]
    public void PartsOfTwoAndOne_GiveTwoThirdsAndOneThird()
    {
        Shares.Split(90m, [2, 1], "GBP").Should().Equal(60m, 30m);
    }

    [Fact]
    public void TheLastShare_TakesWhatTheRoundingLeft_SoTheSharesAddUpToTheWhole()
    {
        Shares.Split(100m, [1, 1, 1], "GBP").Should().Equal(33.33m, 33.33m, 33.34m);
        Shares.Split(100m, [1, 1, 1], "JPY").Should().Equal(33m, 33m, 34m);
        Shares.Split(0.05m, [1, 1], "GBP").Should().Equal(0.03m, 0.02m);
    }

    [Fact]
    public void OnePart_TakesTheWhole()
    {
        Shares.Split(412.37m, [5], "EUR").Should().Equal(412.37m);
    }

    [Fact]
    public void APartOfZero_OrNoPartAtAll_IsRefused()
    {
        var withZero = () => Shares.Split(100m, [1, 0], "GBP");
        var withNone = () => Shares.Split(100m, [], "GBP");

        withZero.Should().Throw<ArgumentException>();
        withNone.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void TheSteps_AddUpToTheAmount_WhichATwelfthRoundedWouldNot()
    {
        var steps = Enumerable.Range(1, 12).Select(step => Shares.Step(100m, step, 12, "GBP")).ToList();

        steps.Sum().Should().Be(100m);
        steps.Should().OnlyContain(step => step == 8.33m || step == 8.34m);
    }
}