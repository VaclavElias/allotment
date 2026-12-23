using Allotment.Domain.Records;

namespace Allotment.Tests.Domain;

public class RecordExplainingTests
{
    [Theory]
    [InlineData(-4.34, RecordExplanation.None, true)]
    [InlineData(-4.34, RecordExplanation.Plots, false)]
    [InlineData(-4.34, RecordExplanation.Transfer, false)]
    [InlineData(10.62, RecordExplanation.Income, true)]
    [InlineData(10.62, RecordExplanation.Line, false)]
    [InlineData(10.62, RecordExplanation.Transfer, false)]
    public void ARecord_IsOpen_WhileItIsWhatItStartedAs(double amount, RecordExplanation explanation, bool isOpen)
    {
        var record = new Record { Description = "A MADE-UP SHOP", Amount = (decimal)amount, Explanation = explanation };

        RecordExplaining.StartsAs(-4.34m).Should().Be(RecordExplanation.None);
        RecordExplaining.StartsAs(10.62m).Should().Be(RecordExplanation.Income);
        RecordExplaining.IsOpen(record).Should().Be(isOpen);
    }

    [Theory]
    [InlineData(RecordExplanation.Income, null, 10, true)]
    [InlineData(RecordExplanation.Income, null, -10, false)]
    [InlineData(RecordExplanation.Line, PlannedLineKind.Income, 10, true)]
    [InlineData(RecordExplanation.Line, PlannedLineKind.Income, -10, false)]
    [InlineData(RecordExplanation.Line, PlannedLineKind.Commitment, -10, true)]
    [InlineData(RecordExplanation.Line, PlannedLineKind.Commitment, 10, false)]
    [InlineData(RecordExplanation.Line, null, -10, false)]
    [InlineData(RecordExplanation.Plots, null, 10, true)]
    [InlineData(RecordExplanation.Plots, null, -10, true)]
    [InlineData(RecordExplanation.Transfer, null, 10, true)]
    [InlineData(RecordExplanation.Transfer, null, -10, true)]
    [InlineData(RecordExplanation.None, null, -10, true)]
    public void AnExplanation_FitsTheWayTheMoneyWent(RecordExplanation explanation, PlannedLineKind? lineKind, double amount, bool fits)
    {
        RecordExplaining.Fits(explanation, (decimal)amount, lineKind).Should().Be(fits);
    }

    [Fact]
    public void OfTheRulesThatFindARecord_TheOneWithTheMostWordsWins_ThenTheFirstOfThePool()
    {
        var grocer = Rule(1, "grocer", position: 0);
        var cornerGrocer = Rule(2, "Corner Grocer", position: 5);
        var cornerGrocerAgain = Rule(3, "CORNER GROCER", position: 2);
        var cafe = Rule(4, "river cafe", position: 1);

        RecordExplaining.RuleFor("CORNER GROCER CD 0001", -4.34m, [grocer, cornerGrocer, cornerGrocerAgain, cafe]).Should().BeSameAs(cornerGrocerAgain);
        RecordExplaining.RuleFor("THE OTHER GROCER", -4.34m, [grocer, cornerGrocer, cafe]).Should().BeSameAs(grocer);
        RecordExplaining.RuleFor("A MADE-UP BAKER", -4.34m, [grocer, cornerGrocer, cafe]).Should().BeNull();
    }

    [Fact]
    public void ARule_TakesOnlyARecordItFits()
    {
        var salary = new PlannedLine { Id = 1, Kind = PlannedLineKind.Income, Name = "Salary", Amount = 2400m, Currency = "GBP" };
        var income = Rule(1, "employer", RecordExplanation.Income);
        var line = Rule(2, "a made-up employer", RecordExplanation.Line);
        line.Line = salary;
        var moneyOutOnly = new RecordRule { Id = 3, Contains = "a made-up employer ltd", Direction = RecordDirection.Out, Explanation = RecordExplanation.Transfer };
        var lineNotLoaded = Rule(4, "a made-up employer limited", RecordExplanation.Line);

        RecordExplaining.RuleFor("A MADE-UP EMPLOYER LTD", 2400m, [income, line, moneyOutOnly]).Should().BeSameAs(line);
        RecordExplaining.RuleFor("A MADE-UP EMPLOYER LTD", -12m, [income, line]).Should().BeNull("money out is no income and pays no income");
        RecordExplaining.RuleFor("A MADE-UP EMPLOYER LTD", -12m, [income, line, moneyOutOnly]).Should().BeSameAs(moneyOutOnly);
        RecordExplaining.RuleFor("A MADE-UP EMPLOYER LIMITED", 2400m, [lineNotLoaded, income]).Should().BeSameAs(income);
    }

    private static RecordRule Rule(int id, string contains, RecordExplanation explanation = RecordExplanation.Transfer, int position = 0) =>
        new() { Id = id, Contains = contains, Explanation = explanation, Position = position };
}