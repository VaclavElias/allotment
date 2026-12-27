using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Says in words when a planned line falls, as in "Every month on the 25th, from January 2027".
/// </summary>
internal static class ScheduleText
{
    internal static string Of(Schedule schedule)
    {
        var first = Month.Of(schedule.StartsOn);

        var text = schedule.IntervalMonths switch
        {
            0 => $"Once, on {Date(schedule.StartsOn)}",
            1 => $"Every month on the {Ordinal(schedule.StartsOn.Day)}, from {first.Name}",
            12 => $"Every year on {schedule.StartsOn.ToString("d MMMM", CultureInfo.InvariantCulture)}, from {first.Year}",
            _ => $"Every {schedule.IntervalMonths} months on the {Ordinal(schedule.StartsOn.Day)}, from {first.Name}"
        };

        return schedule.EndsOn is { } endsOn ? $"{text}, until {Date(endsOn)}" : text;
    }

    internal static string Date(DateOnly date) => date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    private static string Ordinal(int day) => (day % 10, day / 10) switch
    {
        (1, not 1) => $"{day}st",
        (2, not 1) => $"{day}nd",
        (3, not 1) => $"{day}rd",
        _ => $"{day}th"
    };
}