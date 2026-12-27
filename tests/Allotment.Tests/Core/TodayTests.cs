namespace Allotment.Tests.Core;

/// <summary>
/// The day it is comes from one place (D57): it is the day of the zone that is set, or of the clock's own where
/// none is, and the month is that day's. Tried at midnight over the year's end, where a zone moves both.
/// </summary>
public class TodayTests
{
    // Half past eleven at night in UTC on the year's last day: an hour east of it the new year is half an hour old.
    private static readonly DateTimeOffset _yearsEnd = new(2026, 12, 31, 23, 30, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo _anHourEast = TimeZoneInfo.CreateCustomTimeZone("An hour east", TimeSpan.FromHours(1), "An hour east", "An hour east");
    private static readonly TimeZoneInfo _fiveHoursWest = TimeZoneInfo.CreateCustomTimeZone("Five hours west", TimeSpan.FromHours(-5), "Five hours west", "Five hours west");

    [Fact]
    public void TheDay_IsTheDayOfTheZoneThatIsSet_AndTheMonthIsThatDays()
    {
        var today = new Today(new StandingClock(_yearsEnd), _anHourEast);

        today.Date.Should().Be(new DateOnly(2027, 1, 1));
        today.Month.Should().Be(new Month(2027, 1));
    }

    [Fact]
    public void WithNoZoneSet_TheDayIsTheClocksOwn()
    {
        var inUtc = new Today(new StandingClock(_yearsEnd));
        var anHourEast = new Today(new StandingClock(_yearsEnd, _anHourEast));

        inUtc.Date.Should().Be(new DateOnly(2026, 12, 31));
        inUtc.Month.Should().Be(new Month(2026, 12));
        anHourEast.Date.Should().Be(new DateOnly(2027, 1, 1));
        anHourEast.Month.Should().Be(new Month(2027, 1));
    }

    [Fact]
    public void TheZoneThatIsSet_WinsOverTheClocksOwn()
    {
        var today = new Today(new StandingClock(_yearsEnd, _anHourEast), TimeZoneInfo.Utc);

        today.Date.Should().Be(new DateOnly(2026, 12, 31));
    }

    [Fact]
    public void WestOfUtc_ItIsStillTheOldYear_WhenUtcHasTheNewOne()
    {
        var today = new Today(new StandingClock(new DateTimeOffset(2027, 1, 1, 3, 0, 0, TimeSpan.Zero)), _fiveHoursWest);

        today.Date.Should().Be(new DateOnly(2026, 12, 31));
        today.Month.Should().Be(new Month(2026, 12));
    }

    [Fact]
    public void ANamedZone_FollowsItsSummerTime()
    {
        var london = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

        // In winter London's day is UTC's; in summer it is an hour ahead, so half past eleven is the next day.
        new Today(new StandingClock(_yearsEnd), london).Date.Should().Be(new DateOnly(2026, 12, 31));
        new Today(new StandingClock(new DateTimeOffset(2027, 6, 30, 23, 30, 0, TimeSpan.Zero)), london).Date.Should().Be(new DateOnly(2027, 7, 1));
    }

    [Fact]
    public void TheDayARowWasWrittenOn_IsTheZonesDay_OfTheUtcInstantItKeeps()
    {
        var today = new Today(new StandingClock(_yearsEnd), _anHourEast);

        today.DateOf(new DateTime(2026, 12, 31, 22, 59, 0, DateTimeKind.Utc)).Should().Be(new DateOnly(2026, 12, 31));
        today.DateOf(new DateTime(2026, 12, 31, 23, 0, 0, DateTimeKind.Utc)).Should().Be(new DateOnly(2027, 1, 1));

        // A row read with no kind said, or with the machine's, keeps a UTC instant all the same.
        today.DateOf(new DateTime(2026, 12, 31, 23, 0, 0, DateTimeKind.Unspecified)).Should().Be(new DateOnly(2027, 1, 1));
        today.DateOf(new DateTime(2026, 12, 31, 23, 0, 0, DateTimeKind.Local)).Should().Be(new DateOnly(2027, 1, 1));
    }
}