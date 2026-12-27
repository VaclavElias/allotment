namespace Allotment.Tests.Core;

public class PeriodTests
{
    [Fact]
    public void APeriod_IsAMonth_OrAYearFromJanuaryToDecember()
    {
        var march = Period.Of(new Month(2027, 3));
        var year = Period.OfYear(2027);

        (march.IsYear, march.First, march.Last, march.Year).Should().Be((false, new Month(2027, 3), new Month(2027, 3), 2027));
        (year.IsYear, year.First, year.Last, year.Year).Should().Be((true, new Month(2027, 1), new Month(2027, 12), 2027));
        year.Should().NotBe(Period.Of(new Month(2027, 1)), "a year is not its January");
    }

    [Fact]
    public void APeriod_IsWrittenAsAnAddressSaysIt_AndReadBack()
    {
        Period.Of(new Month(2027, 3)).ToString().Should().Be("2027-03");
        Period.OfYear(2027).ToString().Should().Be("2027");
        Period.OfYear(987).ToString().Should().Be("0987");

        Period.Parse("2027-03").Should().Be(Period.Of(new Month(2027, 3)));
        Period.Parse("2027").Should().Be(Period.OfYear(2027));
        Period.Parse("0987").Should().Be(Period.OfYear(987));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("27")]
    [InlineData("0000")]
    [InlineData("2027-13")]
    [InlineData("2027-00")]
    [InlineData("2027-3")]
    [InlineData("2027/03")]
    [InlineData("+202")]
    [InlineData(" 202")]
    [InlineData("2027-03-01")]
    [InlineData("March")]
    public void WhatIsNoMonthAndNoYear_IsNoPeriod(string? text)
    {
        Period.Parse(text).Should().BeNull();
    }

    // The fault the round over the code found: the year 9999 was read, and a page that asked for the month
    // after its December ended its circuit. Step 10 mended it (D59), and the test came here from the faults.
    [Fact]
    public void AYearThatHasNoMonthAfterItsDecember_IsNotReadFromAnAddress()
    {
        Period.Parse("9999").Should().BeNull();
        Period.Parse("9999-12").Should().BeNull();
        Period.Parse("9999-01").Should().BeNull();

        Period.Parse("9998").Should().Be(Period.OfYear(Period.MaxYear));
        Period.Parse("9998-12").Should().Be(Period.Of(new Month(Period.MaxYear, 12)));

        var next = () => Period.OfYear(Period.MaxYear).Last.AddMonths(1);

        next.Should().NotThrow("every month an address can say has a month after it");
    }

    [Fact]
    public void APeriod_IsCalledByItsMonthOrItsYear_AndStepsToTheNext()
    {
        Period.Of(new Month(2027, 3)).Name.Should().Be("March 2027");
        Period.OfYear(2027).Name.Should().Be("2027");

        Period.Of(new Month(2027, 12)).Step(1).Should().Be(Period.Of(new Month(2028, 1)));
        Period.Of(new Month(2027, 1)).Step(-1).Should().Be(Period.Of(new Month(2026, 12)));
        Period.OfYear(2027).Step(-2).Should().Be(Period.OfYear(2025));
    }
}