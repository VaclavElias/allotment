using System.Globalization;

namespace Allotment.Domain;

/// <summary>
/// A month or a whole year: what a drawing adds up, and what an address says of it, "2027-03" for a month
/// and "2027" for a year.
/// </summary>
public readonly record struct Period
{
    private Period(Month first, bool isYear)
    {
        First = first;
        IsYear = isYear;
    }

    /// <summary>
    /// True for a whole year, and false for one month.
    /// </summary>
    public bool IsYear { get; }

    /// <summary>
    /// The month, or the year's January.
    /// </summary>
    public Month First { get; }

    /// <summary>
    /// The month, or the year's December.
    /// </summary>
    public Month Last => IsYear ? new Month(First.Year, 12) : First;

    public int Year => First.Year;

    public static Period Of(Month month) => new(month, false);

    public static Period OfYear(int year) => new(new Month(year, 1), true);

    /// <summary>
    /// The period an address says, "2027-03" or "2027"; null for anything else.
    /// </summary>
    public static Period? Parse(string? text)
    {
        if (text is null) return null;

        if (text.Length == 4 && NumberOf(text) is >= 1 and var year) return OfYear(year);

        if (text.Length != 7 || text[4] != '-') return null;

        return NumberOf(text[..4]) is >= 1 and var ofYear && NumberOf(text[5..]) is >= 1 and <= 12 and var month ? Of(new Month(ofYear, month)) : null;
    }

    public override string ToString() => IsYear ? First.ToString()[..4] : First.ToString();

    // Digits alone: no sign, no space and no separator.
    private static int? NumberOf(string digits) =>
        int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
}