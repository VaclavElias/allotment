namespace Allotment.Domain;

/// <summary>
/// When a planned line falls: on a first date and then every so many months, on the same day or on the month's
/// last where the month is shorter, until a last date when it has one. An interval of 0 is once.
/// </summary>
public readonly record struct Schedule
{
    public Schedule(DateOnly startsOn, int intervalMonths, DateOnly? endsOn = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(intervalMonths);

        StartsOn = startsOn;
        IntervalMonths = intervalMonths;
        EndsOn = endsOn;
    }

    public DateOnly StartsOn { get; }

    /// <summary>
    /// 0 for once, 1 for every month, 12 for every year.
    /// </summary>
    public int IntervalMonths { get; }

    /// <summary>
    /// The last day the line can fall on; null while it has no end.
    /// </summary>
    public DateOnly? EndsOn { get; }

    public bool IsOnce => IntervalMonths == 0;

    public static Schedule Once(DateOnly date) => new(date, 0);

    public static Schedule Monthly(DateOnly startsOn, DateOnly? endsOn = null) => new(startsOn, 1, endsOn);

    public static Schedule Yearly(DateOnly startsOn, DateOnly? endsOn = null) => new(startsOn, 12, endsOn);

    /// <summary>
    /// The date the line falls on in the month, or null when it does not fall in it.
    /// </summary>
    public DateOnly? DateIn(Month month) => NextFrom(month) is { } date && Month.Of(date) == month ? date : null;

    /// <summary>
    /// The first date the line falls on in the month or after it, or null when it falls no more.
    /// </summary>
    public DateOnly? NextFrom(Month month)
    {
        var first = Month.Of(StartsOn);
        var monthsSinceFirst = first.MonthsUntil(month);
        var next = first;

        if (monthsSinceFirst > 0)
        {
            if (IsOnce) return null;

            // The intervals that have begun by the month, rounded up to the one that ends in it or after it.
            var intervals = (monthsSinceFirst + IntervalMonths - 1) / IntervalMonths;
            next = first.AddMonths(intervals * IntervalMonths);
        }

        var date = next.Day(StartsOn.Day);

        return EndsOn is { } endsOn && date > endsOn ? null : date;
    }
}