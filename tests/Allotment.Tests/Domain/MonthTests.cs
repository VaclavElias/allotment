namespace Allotment.Tests.Domain;

public class MonthTests
{
    [Fact]
    public void AMonth_IsNamedWhole_AndInThreeLetters()
    {
        var march = new Month(2027, 3);

        (march.Name, march.ShortName, march.Abbreviation).Should().Be(("March 2027", "Mar 2027", "Mar"));
    }

    [Fact]
    public void AddingMonths_CrossesTheYear()
    {
        new Month(2027, 11).AddMonths(3).Should().Be(new Month(2028, 2));
        new Month(2027, 2).AddMonths(-3).Should().Be(new Month(2026, 11));
    }

    [Fact]
    public void MonthsUntil_CountsForwardsAndBackwards()
    {
        new Month(2027, 11).MonthsUntil(new Month(2028, 2)).Should().Be(3);
        new Month(2027, 11).MonthsUntil(new Month(2027, 11)).Should().Be(0);
        new Month(2028, 2).MonthsUntil(new Month(2027, 11)).Should().Be(-3);
    }

    [Fact]
    public void ADayTheMonthDoesNotHave_IsItsLastDay()
    {
        new Month(2027, 2).Day(31).Should().Be(new DateOnly(2027, 2, 28));
        new Month(2028, 2).Day(31).Should().Be(new DateOnly(2028, 2, 29));
        new Month(2027, 3).Day(31).Should().Be(new DateOnly(2027, 3, 31));
    }

    [Fact]
    public void Months_AreOrderedByTime()
    {
        (new Month(2027, 12) < new Month(2028, 1)).Should().BeTrue();
        (new Month(2028, 1) >= new Month(2028, 1)).Should().BeTrue();
        new[] { new Month(2028, 1), new Month(2027, 6) }.Min().Should().Be(new Month(2027, 6));
    }

    [Fact]
    public void AMonth_IsOfItsDate_AndReadsAsYearAndNumber()
    {
        Month.Of(new DateOnly(2027, 3, 28)).Should().Be(new Month(2027, 3));
        new Month(2027, 3).ToString().Should().Be("2027-03");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void ANumberThatIsNoMonth_IsRefused(int number)
    {
        var create = () => new Month(2027, number);

        create.Should().Throw<ArgumentOutOfRangeException>();
    }
}