namespace Allotment.Tests.Core;

/// <summary>
/// The texts of a rule, a schedule, a rate and a count, which a page shows as they are made here (D60).
/// </summary>
public class TextsTests
{
    private static readonly Month _january = new(2027, 1);

    [Fact]
    public void ARule_SaysWhatItGives_FromWhen_AndUntilWhen()
    {
        RuleText.Of(Rule(new RuleFormula(AllotmentRuleKind.Fixed, new Money(200m, "GBP"), null, _january, null))).Should().Be("200.00 GBP each month, from January 2027");
        RuleText.Of(Rule(new RuleFormula(AllotmentRuleKind.Percentage, null, 12.5m, _january, new Month(2027, 6)))).Should().Be("12.5% of the month's income, from January 2027, until June 2027");
        RuleText.Of(Rule(new RuleFormula(AllotmentRuleKind.Needs, null, null, _january, null))).Should().Be("What its commitments need, spread evenly over the months, from January 2027");
        RuleText.Of(Rule(new RuleFormula(AllotmentRuleKind.Target, null, null, _january, null))).Should().Be("What brings it to its target by the target's month, from January 2027");
        RuleText.Of(Rule(null)).Should().Be(RuleText.Elsewhere, "a rule of a pool the user has no access to has no formula here");
    }

    [Fact]
    public void ADrawing_HasRoomForAFewWordsOfARule()
    {
        RuleText.Short(Rule(new RuleFormula(AllotmentRuleKind.Fixed, new Money(200m, "GBP"), null, _january, null))).Should().Be("200.00 GBP a month");
        RuleText.Short(Rule(new RuleFormula(AllotmentRuleKind.Percentage, null, 10m, _january, null))).Should().Be("10% of income");
        RuleText.Short(Rule(new RuleFormula(AllotmentRuleKind.Needs, null, null, _january, null))).Should().Be("What it needs");
        RuleText.Short(Rule(new RuleFormula(AllotmentRuleKind.Target, null, null, _january, null))).Should().Be("To its target");
        RuleText.Short(Rule(null)).Should().Be("From another pool");
    }

    [Fact]
    public void ASchedule_SaysHowOften_OnWhichDay_FromWhen_AndUntilWhen()
    {
        ScheduleText.Of(Schedule.Once(new DateOnly(2027, 3, 5))).Should().Be("Once, on 5 March 2027");
        ScheduleText.Of(Schedule.Monthly(new DateOnly(2027, 1, 22))).Should().Be("Every month on the 22nd, from January 2027");
        ScheduleText.Of(Schedule.Monthly(new DateOnly(2027, 1, 11), new DateOnly(2027, 12, 31))).Should().Be("Every month on the 11th, from January 2027, until 31 December 2027");
        ScheduleText.Of(Schedule.Monthly(new DateOnly(2027, 1, 1))).Should().Be("Every month on the 1st, from January 2027");
        ScheduleText.Of(Schedule.Monthly(new DateOnly(2027, 1, 3))).Should().Be("Every month on the 3rd, from January 2027");
        ScheduleText.Of(Schedule.Yearly(new DateOnly(2027, 4, 6))).Should().Be("Every year on 6 April, from 2027");
        ScheduleText.Date(new DateOnly(2027, 4, 6)).Should().Be("6 April 2027");
    }

    [Fact]
    public void ARate_SaysWhatOneOfACurrencyIs_AndWhereTheRateIsFrom()
    {
        var perEuro = new ExchangeRates(new Dictionary<string, decimal> { ["GBP"] = 0.8m, ["USD"] = 1.25m });
        var reference = new RatesInUse(perEuro, new DateOnly(2027, 1, 4), []);
        var planned = new RatesInUse(perEuro, null, ["USD"]);

        RateText.Of(reference, ["GBP"], "EUR").Should().Be("1 GBP = 1.25 EUR, the reference rate of 4 January 2027");
        RateText.Of(reference, ["USD", "GBP", "EUR", "GBP"], "EUR").Should().Be("1 GBP = 1.25 EUR, the reference rate of 4 January 2027; 1 USD = 0.8 EUR, the reference rate of 4 January 2027");
        RateText.Of(planned, ["USD"], "GBP").Should().Be("1 USD = 0.64 GBP, your planning rate");
        RateText.Of(planned, ["GBP"], "EUR").Should().Be("1 GBP = 1.25 EUR, the reference rate");
        RateText.Of(reference, ["EUR"], "EUR").Should().BeEmpty("the sum's own currency needs no rate");
        RateText.Of(reference, ["CHF"], "EUR").Should().BeEmpty("a rate that is missing is said elsewhere");
    }

    [Fact]
    public void ACount_IsSaidInWords_AndStartsASentenceWithACapital()
    {
        Plural.Of(0, "record", "records").Should().Be("no records");
        Plural.Of(1, "record", "records").Should().Be("one record");
        Plural.Of(12, "record", "records").Should().Be("12 records");
        Plural.Sentence(Plural.Of(1, "record is", "records are")).Should().Be("One record is");
        Plural.Sentence("12 records").Should().Be("12 records");
        Plural.Sentence("").Should().BeEmpty();
    }

    [Fact]
    public void WhatARuleMoved_IsWhatLeftTheOnePool_AndWhatReachedTheOther()
    {
        var rule = new RuleSummary { Id = 7, From = new NamedPool(1, "Everyday", "EUR", null), To = new NamedPool(2, "Together", "GBP", null) };
        ProjectedAllotment[] allotments = [new(7, 1, 30, 2, 100m, 80m), new(7, 1, 30, 2, 50m, 40m), new(8, 1, 31, 2, 9m, 9m)];

        var moved = MovedAmounts.Of(rule, allotments);

        moved.Should().Be(new MovedAmounts(new Money(150m, "EUR"), new Money(120m, "GBP")));
        moved?.IsInTwoCurrencies.Should().BeTrue();
        MovedAmounts.Of(new RuleSummary { Id = 7 }, allotments).Should().BeNull("a rule between two pools the user has no access to says nothing");
    }

    private static RuleSummary Rule(RuleFormula? formula) => new() { Id = 1, Formula = formula };
}