namespace Allotment.Tests.Core;

/// <summary>
/// The one division (D61), with made-up figures: an amount between plots in its own currency, what each plot
/// takes in the currency of its own pool, and what a sum in one currency says of each. One euro buys 0.80
/// pounds unless a test says another rate.
/// </summary>
public class SharesTests
{
    private static readonly ExchangeRates _rates = Rates(0.80m);

    [Fact]
    public void PartsOfTwoAndOne_GiveTwoThirdsAndOneThird()
    {
        Split(90m, "GBP", 2, 1).Should().Equal(60m, 30m);
    }

    [Fact]
    public void TheLastPlot_TakesWhatTheRoundingLeft_SoThePartsAddUpToTheWhole()
    {
        Split(100m, "GBP", 1, 1, 1).Should().Equal(33.33m, 33.33m, 33.34m);
        Split(100m, "JPY", 1, 1, 1).Should().Equal(33m, 33m, 34m);
        Split(0.05m, "GBP", 1, 1).Should().Equal(0.03m, 0.02m);
    }

    [Fact]
    public void OnePlot_TakesTheWhole()
    {
        Split(412.37m, "EUR", 5).Should().Equal(412.37m);
    }

    [Fact]
    public void AmountsTypedAsParts_AreWhatEachPlotTakes()
    {
        Split(100m, "EUR", 62.50m, 30m, 7.50m).Should().Equal(62.50m, 30m, 7.50m);
    }

    [Fact]
    public void ThePlots_AreTakenInTheOrderOfTheirIds_WhateverOrderTheyComeIn()
    {
        var parts = Shares.Split(100m, "GBP", new Dictionary<int, decimal> { [3] = 1, [1] = 1, [2] = 1 });

        parts.Should().Equal(new ById<decimal>(1, 33.33m), new ById<decimal>(2, 33.33m), new ById<decimal>(3, 33.34m));
    }

    [Fact]
    public void APart_IsNeverMoreThanWhatIsLeft_SoNoneHasTheOtherSign()
    {
        Split(0.03m, "EUR", 1, 1, 1, 1, 1).Should().Equal(0.01m, 0.01m, 0.01m, 0m, 0m);
        Split(-0.03m, "EUR", 1, 1, 1, 1, 1).Should().Equal(-0.01m, -0.01m, -0.01m, 0m, 0m);
        Split(3m, "JPY", 1, 1, 1, 1, 1).Should().Equal(1m, 1m, 1m, 0m, 0m);
    }

    [Fact]
    public void ARefund_IsDividedAsAPayment_WithTheOtherSign()
    {
        Split(-100m, "GBP", 1, 1, 1).Should().Equal(-33.33m, -33.33m, -33.34m);
        Split(-90m, "GBP", 2, 1).Should().Equal(-60m, -30m);
    }

    [Fact]
    public void APartOfZero_OrNoPlotAtAll_IsRefused()
    {
        var withZero = () => Split(100m, "GBP", 1, 0);
        var withNone = () => Split(100m, "GBP");

        withZero.Should().Throw<ArgumentException>();
        withNone.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void WhereEveryPlotIsInOneOtherCurrency_TheWholeIsConverted_AndThenDivided()
    {
        PlotShare[] five = [.. Enumerable.Range(1, 5).Select(plot => new PlotShare(plot, "GBP"))];

        // Five cents of a euro are eight pence at 1.6, and the five parts add up to them.
        var parts = Shares.Split(new Money(0.05m, "EUR"), five, Rates(1.6m));

        parts.Select(part => part.Amount).Should().Equal(Pounds(0.02m), Pounds(0.02m), Pounds(0.02m), Pounds(0.02m), Pounds(0m));
    }

    [Fact]
    public void APlotInTheAmountsCurrency_KeepsItsPart_AndAPlotInAnother_HasItsPartConverted()
    {
        var parts = Shares.Split(new Money(0.04m, "EUR"), [new PlotShare(1, "EUR"), new PlotShare(2, "GBP")], _rates);

        parts.Should().Equal(new ById<Money>(1, Euros(0.02m)), new ById<Money>(2, Pounds(0.02m)));
    }

    [Fact]
    public void ThePartsOfThePlotsOfAnotherCurrency_AreAddedUp_ConvertedTogether_AndDividedAgain()
    {
        PlotShare[] shares = [new PlotShare(1, "GBP"), new PlotShare(2, "EUR"), new PlotShare(3, "GBP")];

        // Of ten euros the plots in pounds take 3.33 and 3.34: 6.67 euros are 5.34 pounds, where the two
        // converted on their own would be 2.66 and 2.67.
        var parts = Shares.Split(new Money(10m, "EUR"), shares, _rates);

        parts.Should().Equal(new ById<Money>(1, Pounds(2.67m)), new ById<Money>(2, Euros(3.33m)), new ById<Money>(3, Pounds(2.67m)));

        // Weights of one and two share what theirs comes to by them: 75 euros are 60 pounds.
        Shares.Split(new Money(100m, "EUR"), [new PlotShare(1, "EUR"), new PlotShare(2, "GBP"), new PlotShare(3, "GBP", 2)], _rates)
            .Should().Equal(new ById<Money>(1, Euros(25m)), new ById<Money>(2, Pounds(20m)), new ById<Money>(3, Pounds(40m)));
    }

    [Fact]
    public void InASumOfOneCurrency_APlotOfItHasItsOwnFigure_AndTheOthersShareTheRest_SoThePartsAddUpToTheAmount()
    {
        var withDollars = new ExchangeRates(new Dictionary<string, decimal> { ["GBP"] = 0.80m, ["USD"] = 1.10m });
        PlotShare[] shares = [new PlotShare(1, "GBP"), new PlotShare(2, "EUR"), new PlotShare(3, "GBP")];
        var ten = new Money(10m, "EUR");

        // In euros, the amount's own: the plot in euros has its 3.33, and the two in pounds share the 6.67 that is left.
        Shares.SplitIn("EUR", ten, shares, withDollars).Select(part => part.Amount).Should().Equal(3.34m, 3.33m, 3.33m);

        // In pounds, where ten euros are eight: the plots in pounds have their 2.67 each, and the plot in euros the 2.66 that is left.
        Shares.SplitIn("GBP", ten, shares, withDollars).Select(part => part.Amount).Should().Equal(2.67m, 2.66m, 2.67m);

        // In dollars no plot has a figure of its own: the eleven dollars are divided between the three.
        Shares.SplitIn("USD", ten, shares, withDollars).Select(part => part.Amount).Should().Equal(3.67m, 3.67m, 3.66m);

        // Where every plot is in the currency asked for, each has its own figure and nothing is left.
        Shares.SplitIn("GBP", new Money(0.05m, "EUR"), [.. Enumerable.Range(1, 5).Select(plot => new PlotShare(plot, "GBP"))], Rates(1.6m))
            .Select(part => part.Amount).Should().Equal(0.02m, 0.02m, 0.02m, 0.02m, 0m);
    }

    [Fact]
    public void TheOrderTheSharesComeIn_AndTheSign_ChangeNoPart()
    {
        PlotShare[] shares = [new PlotShare(1, "GBP"), new PlotShare(2, "EUR"), new PlotShare(3, "GBP")];

        var parts = Shares.Split(new Money(10m, "EUR"), shares, _rates);
        var reversed = Shares.Split(new Money(10m, "EUR"), [.. shares.Reverse()], _rates);
        var refund = Shares.Split(new Money(-10m, "EUR"), shares, _rates);

        reversed.Should().Equal(parts);
        refund.Should().Equal(parts.Select(part => new ById<Money>(part.Id, part.Amount with { Amount = -part.Amount.Amount })));
        Shares.SplitIn("GBP", new Money(-10m, "EUR"), shares, _rates).Select(part => part.Amount).Should().Equal(-2.67m, -2.66m, -2.67m);
    }

    [Fact]
    public void APlotThatTheUserDoesNotSee_CountsAsAnyOther_SoASeenPartStaysWhatItIs()
    {
        // Whoever looks, the division is over every plot: nothing here knows who sees which.
        PlotShare[] all = [new PlotShare(1, "EUR"), new PlotShare(2, "GBP"), new PlotShare(3, "GBP")];
        PlotShare[] seenAlone = [new PlotShare(1, "EUR")];

        Shares.Split(new Money(10m, "EUR"), all, _rates).Of(1).Should().Be(Euros(3.33m));
        Shares.Split(new Money(10m, "EUR"), seenAlone, _rates).Of(1).Should().Be(Euros(10m), "a division that left the others out would say another part");
    }

    [Fact]
    public void APlotTwice_IsRefused_AndACurrencyWithNoRate_IsNamed()
    {
        var twice = () => Shares.Split(new Money(10m, "EUR"), [new PlotShare(1, "EUR"), new PlotShare(1, "EUR")], _rates);
        var withNoRate = () => Shares.Split(new Money(10m, "EUR"), [new PlotShare(1, "USD")], _rates);

        twice.Should().Throw<ArgumentException>();
        withNoRate.Should().Throw<MissingRateException>().Which.Currency.Should().Be("USD");
    }

    [Fact]
    public void TheSteps_AddUpToTheAmount_WhichATwelfthRoundedWouldNot()
    {
        var steps = Enumerable.Range(1, 12).Select(step => Shares.Step(100m, step, 12, "GBP")).ToList();

        steps.Sum().Should().Be(100m);
        steps.Should().OnlyContain(step => step == 8.33m || step == 8.34m);
    }

    // What the plots 1, 2 and so on take of an amount, by the parts given in that order.
    private static IEnumerable<decimal> Split(decimal amount, string currency, params decimal[] parts) =>
        Shares.Split(amount, currency, parts.Select((part, index) => (PlotId: index + 1, Parts: part)).ToDictionary(plot => plot.PlotId, plot => plot.Parts)).Select(part => part.Amount);

    private static ExchangeRates Rates(decimal gbpPerEuro) => new(new Dictionary<string, decimal> { ["GBP"] = gbpPerEuro });

    private static Money Euros(decimal amount) => new(amount, "EUR");

    private static Money Pounds(decimal amount) => new(amount, "GBP");
}