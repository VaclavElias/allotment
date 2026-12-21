namespace Allotment.Tests.Domain;

public class ScheduleTests
{
    [Fact]
    public void AMonthlyLineOnThe31st_FallsOnTheLastDayOfAShorterMonth()
    {
        var schedule = Schedule.Monthly(new DateOnly(2027, 1, 31));

        schedule.DateIn(new Month(2027, 1)).Should().Be(new DateOnly(2027, 1, 31));
        schedule.DateIn(new Month(2027, 2)).Should().Be(new DateOnly(2027, 2, 28));
        schedule.DateIn(new Month(2027, 3)).Should().Be(new DateOnly(2027, 3, 31));
        schedule.DateIn(new Month(2028, 2)).Should().Be(new DateOnly(2028, 2, 29));
    }

    [Fact]
    public void ALine_DoesNotFallBeforeItsFirstDate()
    {
        Schedule.Monthly(new DateOnly(2027, 3, 1)).DateIn(new Month(2027, 2)).Should().BeNull();
    }

    [Fact]
    public void AQuarterlyLine_FallsEveryThirdMonth()
    {
        var schedule = new Schedule(new DateOnly(2027, 1, 15), 3);

        schedule.DateIn(new Month(2027, 2)).Should().BeNull();
        schedule.DateIn(new Month(2027, 3)).Should().BeNull();
        schedule.DateIn(new Month(2027, 4)).Should().Be(new DateOnly(2027, 4, 15));
        schedule.DateIn(new Month(2028, 1)).Should().Be(new DateOnly(2028, 1, 15));
    }

    [Fact]
    public void ALineThatFallsOnce_FallsInItsOwnMonthOnly()
    {
        var schedule = Schedule.Once(new DateOnly(2027, 4, 10));

        schedule.IsOnce.Should().BeTrue();
        schedule.DateIn(new Month(2027, 4)).Should().Be(new DateOnly(2027, 4, 10));
        schedule.DateIn(new Month(2027, 5)).Should().BeNull();
        schedule.DateIn(new Month(2028, 4)).Should().BeNull();
    }

    [Fact]
    public void ALineWithALastDate_FallsNoMoreAfterIt()
    {
        var schedule = Schedule.Monthly(new DateOnly(2027, 1, 28), new DateOnly(2027, 6, 30));

        schedule.DateIn(new Month(2027, 6)).Should().Be(new DateOnly(2027, 6, 28));
        schedule.DateIn(new Month(2027, 7)).Should().BeNull();
        schedule.NextFrom(new Month(2027, 7)).Should().BeNull();
    }

    [Fact]
    public void TheNextDate_IsTheFirstInTheMonthOrAfterIt()
    {
        var yearly = Schedule.Yearly(new DateOnly(2027, 12, 15));

        yearly.NextFrom(new Month(2027, 1)).Should().Be(new DateOnly(2027, 12, 15));
        yearly.NextFrom(new Month(2027, 12)).Should().Be(new DateOnly(2027, 12, 15));
        yearly.NextFrom(new Month(2028, 1)).Should().Be(new DateOnly(2028, 12, 15));
        Schedule.Once(new DateOnly(2027, 4, 10)).NextFrom(new Month(2027, 5)).Should().BeNull();
    }

    [Fact]
    public void AnIntervalBelowZero_IsRefused()
    {
        var create = () => new Schedule(new DateOnly(2027, 1, 1), -1);

        create.Should().Throw<ArgumentOutOfRangeException>();
    }
}