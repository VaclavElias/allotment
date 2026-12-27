namespace Allotment.Tests.Core;

/// <summary>
/// What the dialog of a planned line sends checks itself (D53): <see cref="PlannedLineInput.Refusal()"/>, and
/// <see cref="PlanInput"/> for a line made of records.
/// </summary>
public class PlannedLineInputTests
{
    private static readonly PlannedLineInput _rent = new() { Name = "Rent", Amount = 900m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 28), IntervalMonths = 1, Shares = [new PlannedShareInput(3)] };

    [Fact]
    public void ALineThatCanBeStored_IsNotRefused()
    {
        _rent.Refusal().Should().BeNull();
        _rent.Refusal(PlannedLineKind.Commitment).Should().BeNull();
        (_rent with { Shares = [] }).Refusal(PlannedLineKind.Income).Should().BeNull();
        (_rent with { IntervalMonths = 0, EndsOn = _rent.StartsOn }).Refusal().Should().BeNull();
        (_rent with { IntervalMonths = PlannedLineInput.MaxIntervalMonths }).Refusal().Should().BeNull();
    }

    [Fact]
    public void ALineThatCannotBeStored_IsRefusedWithItsSentence()
    {
        (_rent with { Name = "  " }).Refusal().Should().Match("*line name*");
        (_rent with { Name = new string('n', PlannedLine.NameMaxLength + 1) }).Refusal().Should().Match("*line name*");
        (_rent with { Amount = 0m }).Refusal().Should().Match("*above zero*");
        (_rent with { Amount = -5m }).Refusal().Should().Match("*above zero*");
        (_rent with { Amount = 0.004m }).Refusal().Should().Match("*above zero*", "it rounds to nothing");
        (_rent with { Currency = "XXX" }).Refusal().Should().Match("*'XXX' is not a currency*");
        (_rent with { IntervalMonths = -1 }).Refusal().Should().Match("*once*every 1 to 120 months*");
        (_rent with { IntervalMonths = PlannedLineInput.MaxIntervalMonths + 1 }).Refusal().Should().Match("*once*");
        (_rent with { EndsOn = _rent.StartsOn.AddDays(-1) }).Refusal().Should().Match("*last date*");
        (_rent with { Shares = [new PlannedShareInput(3, 0)] }).Refusal().Should().Match("*parts above zero*");
        (_rent with { Shares = [new PlannedShareInput(3), new PlannedShareInput(3, 2)] }).Refusal().Should().Match("*one share*");
    }

    [Fact]
    public void AnIncomeHasNoShares_AndACommitmentHasAtLeastOne()
    {
        _rent.Refusal(PlannedLineKind.Income).Should().Match("*income*no shares*");
        (_rent with { Shares = [] }).Refusal(PlannedLineKind.Commitment).Should().Match("*commitment*at least one plot*");
        (_rent with { Name = "", Shares = [] }).Refusal(PlannedLineKind.Commitment).Should().Match("*line name*", "what is wrong with the line whatever its kind is said first");
    }

    [Fact]
    public void ALineMadeOfRecords_IsRefusedForItsLine_AndForTheWordsOfItsRule()
    {
        var plan = new PlanInput { Kind = PlannedLineKind.Commitment, Line = _rent, Records = [new RepeatedRecord(1, new DateOnly(2027, 1, 28), -900m, RecordExplanation.None)] };

        plan.Refusal().Should().BeNull();
        (plan with { RuleText = "river lettings, the landlord" }).Refusal().Should().BeNull();
        (plan with { Kind = PlannedLineKind.Income }).Refusal().Should().Match("*income*no shares*");
        (plan with { Line = _rent with { Amount = 0m } }).Refusal().Should().Match("*above zero*");
        (plan with { RuleText = " , " }).Refusal().Should().Match("*words to look for*");
        (plan with { RuleText = new string('w', RecordRule.ContainsMaxLength + 1) }).Refusal().Should().Match("*words to look for*");
    }
}