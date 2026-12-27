namespace Allotment.Tests.Core;

public class ExplanationInputTests
{
    [Fact]
    public void AnExplanation_IsRefusedForTheWordsOfTheRuleItAsksFor_AndForNothingElse()
    {
        ExplanationInput.Of(RecordExplanation.Transfer).Refusal().Should().BeNull();
        ExplanationInput.Line(7).Refusal().Should().BeNull();
        (ExplanationInput.Line(7) with { RuleText = "a made-up network" }).Refusal().Should().BeNull();
        (ExplanationInput.Line(7) with { RuleText = "  ,  " }).Refusal().Should().Match("*words to look for*");
        (ExplanationInput.Line(7) with { RuleText = new string('w', RecordRule.ContainsMaxLength + 1) }).Refusal().Should().Match("*words to look for*");
    }

    [Fact]
    public void WhatADialogSends_PassesTheCheck()
    {
        ExplanationInput[] sent =
        [
            ExplanationInput.Of(RecordExplanation.None),
            ExplanationInput.Of(RecordExplanation.Income),
            ExplanationInput.Of(RecordExplanation.Transfer) with { RuleText = "to savings" },
            ExplanationInput.Line(7) with { RuleText = "a made-up network" },
            ExplanationInput.Plots(new RecordShareInput(3, 2), new RecordShareInput(4)),
            ExplanationInput.Plots(new RecordShareInput(3)) with { RuleText = "corner grocer" }
        ];

        foreach (var said in sent)
        {
            var check = said.Check;

            check.Should().NotThrow();
        }
    }

    [Fact]
    public void WhatIsNoExplanation_IsAMistakeOfTheCode()
    {
        ExplanationInput[] mistaken =
        [
            new() { Explanation = RecordExplanation.Line },
            new() { Explanation = RecordExplanation.Plots },
            new() { Explanation = RecordExplanation.Transfer, PlannedLineId = 7 },
            new() { Explanation = RecordExplanation.Income, Shares = [new RecordShareInput(3)] },
            ExplanationInput.Line(7) with { Shares = [new RecordShareInput(3)] },
            ExplanationInput.Plots(new RecordShareInput(3), new RecordShareInput(3)),
            ExplanationInput.Plots(new RecordShareInput(3, 0)),
            ExplanationInput.Of(RecordExplanation.None) with { RuleText = "cafe" },
            ExplanationInput.Plots(new RecordShareInput(3), new RecordShareInput(4)) with { RuleText = "cafe" }
        ];

        foreach (var said in mistaken)
        {
            var check = said.Check;

            check.Should().Throw<ArgumentException>();
        }
    }
}