using System.Globalization;

namespace Allotment.Tests.Core;

public class RecordSearchTests
{
    [Fact]
    public void ASearch_IsItsWords_WithNoneForNothingTyped_AndNoMoreThanItLooksFor()
    {
        RecordSearch.Words(null).Should().BeEmpty();
        RecordSearch.Words("   ").Should().BeEmpty();
        RecordSearch.Words("  corner   GROCER\t41.20 ").Should().Equal("corner", "GROCER", "41.20");
        RecordSearch.Words("one two three four five six seven eight").Should().HaveCount(RecordSearch.MaxWords).And.EndWith("six");
    }

    [Theory]
    [InlineData("41.20", "41.2")]
    [InlineData("41,20", "41.2")]
    [InlineData("-41.20", "41.2")]
    [InlineData("75", "75")]
    [InlineData("0001", "1")]
    public void AWordThatIsANumber_IsAnAmount_WithoutItsSign(string word, string amount)
    {
        RecordSearch.Amount(word).Should().Be(decimal.Parse(amount, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void AMonthOrAYearIsNamed_AfterDateAndAColon_AndIsNoWord()
    {
        RecordSearch.Periods("date:2026 grocer DATE:2026-11 date: date:11 date:2026-13 date:soon").Should().Equal(Period.OfYear(2026), Period.Of(new Month(2026, 11)));
        RecordSearch.Words("date:2026 grocer DATE:2026-11 date: date:soon").Should().Equal("grocer");
        RecordSearch.Periods("2026 dates:2026").Should().BeEmpty("a word names a month or a year only where it starts so");
        RecordSearch.Periods(null).Should().BeEmpty();

        RecordSearch.IsAny("date:2026").Should().BeTrue();
        RecordSearch.IsAny("date:").Should().BeFalse("a search half typed asks for nothing");

        RecordSearch.DateTerm(Period.OfYear(2026)).Should().Be("date:2026");
        RecordSearch.DateTerm(Period.Of(new Month(2026, 3))).Should().Be("date:2026-03");
        RecordSearch.Periods(RecordSearch.DateTerm(Period.Of(new Month(2026, 3)))).Should().Equal(Period.Of(new Month(2026, 3)));
    }

    [Fact]
    public void APlotIsNamed_AfterPlotAndAColon_WithADashForASpace_AndIsNoWord()
    {
        RecordSearch.Plots("plot:food grocer PLOT:Eating-out plot: plot:-- > 20").Should().Equal("food", "Eating out");
        RecordSearch.Words("plot:food grocer PLOT:Eating-out plot: plot:-- > 20").Should().Equal("grocer");
        RecordSearch.Limits("plot:food grocer > 20").Should().Equal(new AmountLimit(AmountComparison.More, 20m));
        RecordSearch.Plots("food plots: a-plot:b").Should().BeEmpty("a word names a plot only where it starts so");
        RecordSearch.Plots(null).Should().BeEmpty();

        RecordSearch.IsAny("plot:food").Should().BeTrue();
        RecordSearch.IsAny("plot:").Should().BeFalse("a search half typed asks for nothing");
        RecordSearch.Plots("plot:a plot:b plot:c plot:d plot:e plot:f plot:g").Should().HaveCount(RecordSearch.MaxWords);
    }

    [Fact]
    public void APlotIsFound_ByItsWholeName_AndWhereNoneIsCalledSo_ByAPartOfIt()
    {
        Plot[] plots =
        [
            new() { Id = 1, Name = "Tax" },
            new() { Id = 2, Name = "Council Tax" },
            new() { Id = 3, Name = "Eating out" },
            new() { Id = 4, Name = "Self-employment" },
            new() { Id = 5, Name = "Údržba" }
        ];

        RecordSearch.PlotsNamed("tax", plots).Should().Equal([1], "the plot called so, and not every plot with the word");
        RecordSearch.PlotsNamed("council", plots).Should().Equal(2);
        RecordSearch.PlotsNamed("ta", plots).Should().Equal(1, 2);
        RecordSearch.PlotsNamed("EATING OUT", plots).Should().Equal(3);
        RecordSearch.PlotsNamed("eat", plots).Should().Equal(3);
        RecordSearch.PlotsNamed("self employment", plots).Should().Equal([4], "a dash in a plot's name is a space too");
        RecordSearch.PlotsNamed("udrzba", plots).Should().Equal(5);
        RecordSearch.PlotsNamed("holiday", plots).Should().BeEmpty();
        RecordSearch.PlotsNamed(" ", plots).Should().BeEmpty();
    }

    [Fact]
    public void AnAccountIsNamed_AfterAccountAndAColon_AndFound_AsAPlotIs()
    {
        BankAccount[] accounts =
        [
            new() { Id = 1, Name = "Current", Currency = "GBP" },
            new() { Id = 2, Name = "Credit Card", Currency = "GBP" },
            new() { Id = 3, Name = "Savings - Holiday", Currency = "GBP" }
        ];

        RecordSearch.BankAccounts("account:credit-card bookshop ACCOUNT:Current account: plot:food > 20").Should().Equal("credit card", "Current");
        RecordSearch.Words("account:credit-card bookshop plot:food").Should().Equal("bookshop");
        RecordSearch.Plots("account:credit-card bookshop plot:food").Should().Equal("food");
        RecordSearch.IsAny("account:current").Should().BeTrue();
        RecordSearch.IsAny("account:").Should().BeFalse("a search half typed asks for nothing");

        RecordSearch.BankAccountsNamed("credit card", accounts).Should().Equal(2);
        RecordSearch.BankAccountsNamed("card", accounts).Should().Equal(2);
        RecordSearch.BankAccountsNamed("c", accounts).Should().Equal(1, 2);
        RecordSearch.BankAccountsNamed("savings holiday", accounts).Should().Equal([3], "the dash and the spaces of a name are one space");
        RecordSearch.BankAccountsNamed("cash", accounts).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Credit Card", "account:credit-card")]
    [InlineData("Savings - Holiday", "account:savings-holiday")]
    [InlineData("  Current ", "account:current")]
    public void WhatIsTypedForAnAccount_IsItsName_WithADashForItsSpaces_AndFindsIt(string name, string term)
    {
        RecordSearch.AccountTerm(name).Should().Be(term);

        var asked = RecordSearch.BankAccounts(term).Should().ContainSingle().Subject;
        RecordSearch.BankAccountsNamed(asked, [new BankAccount { Id = 7, Name = name, Currency = "GBP" }]).Should().Equal(7);
    }

    [Theory]
    [InlineData("Food", "plot:food")]
    [InlineData("Eating out", "plot:eating-out")]
    [InlineData("Maintenance + Roof", "plot:maintenance-+-roof")]
    public void WhatIsTypedForAPlot_IsItsName_WithADashForItsSpaces_AndFindsIt(string name, string term)
    {
        RecordSearch.PlotTerm(name).Should().Be(term);

        var asked = RecordSearch.Plots(term).Should().ContainSingle().Subject;
        RecordSearch.PlotsNamed(asked, [new Plot { Id = 7, Name = name, StartsOn = new Month(2027, 1) }]).Should().Equal(7);
    }

    [Fact]
    public void ASignBeforeAnAmount_IsALimit_AgainstItOrAfterASpace_AndNoWord()
    {
        RecordSearch.Limits(null).Should().BeEmpty();
        RecordSearch.Limits("grocer 41.20").Should().BeEmpty();
        RecordSearch.Limits("> 500").Should().Equal(new AmountLimit(AmountComparison.More, 500));
        RecordSearch.Limits(">500").Should().Equal(new AmountLimit(AmountComparison.More, 500));
        RecordSearch.Limits(">= 41,20  <=-60").Should().Equal(new AmountLimit(AmountComparison.AtLeast, 41.2m), new AmountLimit(AmountComparison.AtMost, 60));
        RecordSearch.Limits("< 20 grocer =7").Should().Equal(new AmountLimit(AmountComparison.Less, 20), new AmountLimit(AmountComparison.Equal, 7));
        RecordSearch.Limits("> 0").Should().Equal(new AmountLimit(AmountComparison.More, 0));

        RecordSearch.Words("> 500").Should().BeEmpty();
        RecordSearch.Words("< 20 grocer =7").Should().Equal("grocer");
        RecordSearch.Words("one two three four five > 6 seven").Should().Equal("one", "two", "three", "four", "five");
    }

    [Fact]
    public void ASignWithNoAmount_AsksForNothing_AndOneBeforeAWordIsPartOfIt()
    {
        RecordSearch.Words(">").Should().BeEmpty();
        RecordSearch.Limits(">").Should().BeEmpty();
        RecordSearch.Words("> grocer").Should().Equal("grocer");
        RecordSearch.Limits("> grocer").Should().BeEmpty();
        RecordSearch.Words("=grocer <3a").Should().Equal("=grocer", "<3a");
        RecordSearch.Limits("=grocer <3a").Should().BeEmpty();

        RecordSearch.IsAny(null).Should().BeFalse();
        RecordSearch.IsAny("  ").Should().BeFalse();
        RecordSearch.IsAny(">=").Should().BeFalse();
        RecordSearch.IsAny("grocer").Should().BeTrue();
        RecordSearch.IsAny("< 20").Should().BeTrue();
    }

    [Theory]
    [InlineData(AmountComparison.Equal, "500", true)]
    [InlineData(AmountComparison.Equal, "-500", true)]
    [InlineData(AmountComparison.Equal, "500.01", false)]
    [InlineData(AmountComparison.More, "500.01", true)]
    [InlineData(AmountComparison.More, "-500.01", true)]
    [InlineData(AmountComparison.More, "500", false)]
    [InlineData(AmountComparison.AtLeast, "-500", true)]
    [InlineData(AmountComparison.AtLeast, "499.99", false)]
    [InlineData(AmountComparison.Less, "-499.99", true)]
    [InlineData(AmountComparison.Less, "500", false)]
    [InlineData(AmountComparison.AtMost, "500", true)]
    [InlineData(AmountComparison.AtMost, "-500.01", false)]
    public void ALimit_IsAboutTheSizeOfAnAmount_WhicheverWayTheMoneyWent(AmountComparison comparison, string amount, bool holds)
    {
        new AmountLimit(comparison, 500).Holds(decimal.Parse(amount, CultureInfo.InvariantCulture)).Should().Be(holds);
    }

    [Theory]
    [InlineData("grocer")]
    [InlineData("0")]
    [InlineData("0,00")]
    [InlineData("1,234.50")]
    [InlineData("12a")]
    [InlineData("1e3")]
    public void AWordThatIsNoNumber_OrIsZero_IsNoAmount(string word)
    {
        RecordSearch.Amount(word).Should().BeNull();
    }
}