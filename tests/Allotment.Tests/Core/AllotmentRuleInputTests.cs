namespace Allotment.Tests.Core;

/// <summary>
/// What the dialog of an allotment rule sends checks itself (D53): <see cref="AllotmentRuleInput.Refusal"/>.
/// </summary>
public class AllotmentRuleInputTests
{
    private static readonly Month _january = new(2027, 1);

    private static readonly AllotmentRuleInput _fixed = new() { PlotId = 3, Kind = AllotmentRuleKind.Fixed, Amount = 50m, Currency = "GBP", FromMonth = _january };

    private static readonly AllotmentRuleInput _percentage = new() { PlotId = 3, Kind = AllotmentRuleKind.Percentage, Percentage = 25m, FromMonth = _january };

    [Fact]
    public void ARuleThatCanBeStored_IsNotRefused()
    {
        _fixed.Refusal().Should().BeNull();
        _percentage.Refusal().Should().BeNull();
        (_percentage with { Percentage = 100m }).Refusal().Should().BeNull();
        (_percentage with { Percentage = 0.01m, UntilMonth = _january }).Refusal().Should().BeNull("a rule can hold for one month");
        new AllotmentRuleInput { PlotId = 3, Kind = AllotmentRuleKind.Needs, FromMonth = _january }.Refusal().Should().BeNull();
        new AllotmentRuleInput { PlotId = null, Kind = AllotmentRuleKind.Target, FromMonth = _january, UntilMonth = new Month(2027, 12) }.Refusal().Should().BeNull("which plot is the service's to ask");
    }

    // What a kind has no use for is not looked at: it is left out of what is stored.
    [Fact]
    public void WhatAKindHasNoUseFor_IsNotHeldAgainstIt()
    {
        new AllotmentRuleInput { PlotId = 3, Kind = AllotmentRuleKind.Needs, Amount = -5m, Currency = "XXX", Percentage = 500m, FromMonth = _january }.Refusal().Should().BeNull();
        (_fixed with { Percentage = 0m }).Refusal().Should().BeNull();
        (_percentage with { Amount = 0m, Currency = "XXX" }).Refusal().Should().BeNull();
    }

    [Fact]
    public void AFixedRule_HasAnAmountAboveZero_InACurrencyThatIsOffered()
    {
        (_fixed with { Amount = null }).Refusal().Should().Match("*amount above zero*");
        (_fixed with { Amount = 0m }).Refusal().Should().Match("*amount above zero*");
        (_fixed with { Amount = -1m }).Refusal().Should().Match("*amount above zero*");
        (_fixed with { Amount = 0.004m }).Refusal().Should().Match("*amount above zero*", "it rounds to nothing");
        (_fixed with { Currency = null }).Refusal().Should().Match("*is not a currency*");
        (_fixed with { Currency = "XXX" }).Refusal().Should().Match("*'XXX' is not a currency*");
    }

    [Fact]
    public void APercentageRule_GivesMoreThanNothing_AndAtMostAll()
    {
        (_percentage with { Percentage = null }).Refusal().Should().Match("*more than 0 and at most 100*");
        (_percentage with { Percentage = 0m }).Refusal().Should().Match("*more than 0 and at most 100*");
        (_percentage with { Percentage = 100.01m }).Refusal().Should().Match("*more than 0 and at most 100*");
    }

    [Fact]
    public void ARulesLastMonth_IsNotBeforeItsFirst()
    {
        (_fixed with { UntilMonth = new Month(2026, 12) }).Refusal().Should().Match("*last month*");
        new AllotmentRuleInput { PlotId = 3, Kind = AllotmentRuleKind.Target, FromMonth = _january, UntilMonth = new Month(2026, 12) }.Refusal().Should().Match("*last month*");
    }
}