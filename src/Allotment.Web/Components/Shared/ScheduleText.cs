using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Says in words when a planned line falls, as in "Every month on the 25th, from January 2027".
/// </summary>
internal static class ScheduleText
{
    internal static string Of(PlannedLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        var first = Month.Of(line.StartsOn);

        var text = line.IntervalMonths switch
        {
            0 => $"Once, on {Date(line.StartsOn)}",
            1 => $"Every month on the {Ordinal(line.StartsOn.Day)}, from {first.Name}",
            12 => $"Every year on {line.StartsOn.ToString("d MMMM", CultureInfo.InvariantCulture)}, from {first.Year}",
            _ => $"Every {line.IntervalMonths} months on the {Ordinal(line.StartsOn.Day)}, from {first.Name}"
        };

        return line.EndsOn is { } endsOn ? $"{text}, until {Date(endsOn)}" : text;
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