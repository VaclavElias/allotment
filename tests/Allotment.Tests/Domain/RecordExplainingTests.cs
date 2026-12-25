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
    public void OfTwoRules_TheLongestPhraseThatWasFoundWins_NotTheLongestList()
    {
        var shops = Rule(1, "grocer, baker, butcher, a made-up market hall", position: 0);
        var cornerGrocer = Rule(2, "corner grocer", position: 1);

        RecordExplaining.RuleFor("CORNER GROCER", -4.34m, [shops, cornerGrocer]).Should().BeSameAs(cornerGrocer);
        RecordExplaining.RuleFor("THE OTHER GROCER", -4.34m, [shops, cornerGrocer]).Should().BeSameAs(shops);
    }

    [Fact]
    public void OfTwoRulesWithPhrasesAsLong_TheOneAboutOneDirectionWins()
    {
        var either = Rule(1, "grocer", position: 0);
        var moneyOut = new RecordRule { Id = 2, Contains = "GROCER", Direction = RecordDirection.Out, Explanation = RecordExplanation.Transfer, Position = 1 };

        RecordExplaining.RuleFor("CORNER GROCER", -4.34m, [either, moneyOut]).Should().BeSameAs(moneyOut);
        RecordExplaining.RuleFor("CORNER GROCER", 4.34m, [either, moneyOut]).Should().BeSameAs(either);
    }

    [Fact]
    public void TwoRulesTie_WhereTheyFindOneRecordByPhrasesAsLong_AndLeadToDifferentPlaces()
    {
        var food = Plots(1, "food, deli", plotId: 1, position: 0);
        var eatingOut = Plots(2, "nest, noodle", plotId: 2, position: 1);
        var hall = Plots(3, "hall", plotId: 1, position: 2);
        (string, decimal)[] records =
        [
            ("NEST FOOD HALL", -4m),
            ("NEST FOOD HALL", -5m),
            ("NEST FOOD HALL", 5m),
            ("Nest Food Court", -3m),
            ("NOODLE DELI", -8m),
            ("FOOD HALL", -2m),
            ("CORNER GROCER", -4.34m)
        ];

        var tie = RecordExplaining.Ties([food, eatingOut, hall], records).Should().ContainSingle("a longer phrase wins, and two rules that lead to one place do not tie").Subject;

        tie.Should().BeEquivalentTo(new { TakingPhrase = "food", OtherPhrase = "nest", Description = "NEST FOOD HALL", Records = 4 });
        tie.Taking.Should().BeSameAs(food);
        tie.Other.Should().BeSameAs(eatingOut);

        // A rule about money out alone is the more particular: it takes the money out with no tie.
        var moneyOut = new RecordRule { Id = 4, Contains = "nest", Direction = RecordDirection.Out, Explanation = RecordExplanation.Transfer, Position = 3 };

        RecordExplaining.Ties([food, eatingOut, hall, moneyOut], records).Should().ContainSingle().Which.Should().BeEquivalentTo(new { Description = "NEST FOOD HALL", Records = 1 });
        RecordExplaining.Ties([food], records).Should().BeEmpty();
        RecordExplaining.Ties([food, eatingOut], []).Should().BeEmpty();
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

    [Fact]
    public void ARecord_IsExplainedAsARuleSays_WhereItPaysTheRulesLine_OrIsGivenWholeToItsPlot()
    {
        var toFood = Plots(1, "corner grocer", plotId: 4, position: 0);
        var toInternet = new RecordRule { Id = 2, Contains = "made-up network", Explanation = RecordExplanation.Line, PlannedLineId = 9 };
        var transfer = Rule(3, "savings");

        RecordExplaining.IsAs(toFood, RecordExplanation.Plots, null, [4]).Should().BeTrue();
        RecordExplaining.IsAs(toFood, RecordExplanation.Plots, null, [5]).Should().BeFalse("it is given to another plot");
        RecordExplaining.IsAs(toFood, RecordExplanation.Plots, null, [4, 5]).Should().BeFalse("it is shared with another plot");
        RecordExplaining.IsAs(toFood, RecordExplanation.Transfer, null, []).Should().BeFalse();
        RecordExplaining.IsAs(toInternet, RecordExplanation.Line, 9, []).Should().BeTrue();
        RecordExplaining.IsAs(toInternet, RecordExplanation.Line, 8, []).Should().BeFalse("it pays another line");
        RecordExplaining.IsAs(transfer, RecordExplanation.Transfer, null, []).Should().BeTrue();
        RecordExplaining.IsAs(transfer, RecordExplanation.Income, null, []).Should().BeFalse();
    }

    private static RecordRule Rule(int id, string contains, RecordExplanation explanation = RecordExplanation.Transfer, int position = 0) =>
        new() { Id = id, Contains = contains, Explanation = explanation, Position = position };

    private static RecordRule Plots(int id, string contains, int plotId, int position) =>
        new() { Id = id, Contains = contains, Explanation = RecordExplanation.Plots, PlotId = plotId, Position = position };
}