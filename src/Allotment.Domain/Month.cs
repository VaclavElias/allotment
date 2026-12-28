using System.Globalization;

namespace Allotment.Domain;

/// <summary>
/// A month of a year, with no day: what the projection counts in. It is in the domain because the entities
/// keep it: a property of this type is a column, which <c>MonthConverter</c> stores as the date of the month's
/// first day.
/// </summary>
public readonly record struct Month : IComparable<Month>
{
    public Month(int year, int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, 12);

        Year = year;
        Number = number;
    }

    public int Year { get; }

    /// <summary>
    /// The month's number in its year, 1 for January.
    /// </summary>
    public int Number { get; }

    public DateOnly FirstDay => new(Year, Number, 1);

    public int Days => DateTime.DaysInMonth(Year, Number);

    /// <summary>
    /// The month as a person reads it, as in "March 2027".
    /// </summary>
    public string Name => FirstDay.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>
    /// The month in three letters with its year, as in "Mar 2027", for where the whole name has no room.
    /// </summary>
    public string ShortName => $"{Abbreviation} {Year}";

    /// <summary>
    /// The month in three letters, as in "Mar", for where the year stands beside it.
    /// </summary>
    public string Abbreviation => FirstDay.ToString("MMM", CultureInfo.InvariantCulture);

    public static Month Of(DateOnly date) => new(date.Year, date.Month);

    /// <summary>
    /// The day of that number in this month, or the month's last day where the month is shorter.
    /// </summary>
    public DateOnly Day(int day)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(day, 1);

        return new DateOnly(Year, Number, Math.Min(day, Days));
    }

    public Month AddMonths(int months) => Of(FirstDay.AddMonths(months));

    /// <summary>
    /// How many months lie from this one to the other: 0 for the same month, negative for an earlier one.
    /// </summary>
    public int MonthsUntil(Month other) => (other.Year - Year) * 12 + other.Number - Number;

    public int CompareTo(Month other) => -MonthsUntil(other);

    public static bool operator <(Month left, Month right) => left.CompareTo(right) < 0;

    public static bool operator >(Month left, Month right) => left.CompareTo(right) > 0;

    public static bool operator <=(Month left, Month right) => left.CompareTo(right) <= 0;

    public static bool operator >=(Month left, Month right) => left.CompareTo(right) >= 0;

    public override string ToString() => $"{Year:0000}-{Number:00}";
}