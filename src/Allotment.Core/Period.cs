using System.Globalization;

namespace Allotment.Core;

/// <summary>
/// A month or a whole year: what a drawing adds up, and what an address says of it, "2027-03" for a month
/// and "2027" for a year.
/// </summary>
public readonly record struct Period
{
    /// <summary>
    /// The last year an address can say: every month of it has a month after it, which whoever reads the
    /// records of a period asks for (D59). The year 9999 has a December with none.
    /// </summary>
    public const int MaxYear = 9998;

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

    /// <summary>
    /// What it is called above a drawing: "March 2027" for a month and "2027" for a year.
    /// </summary>
    public string Name => IsYear ? ToString() : First.Name;

    public static Period Of(Month month) => new(month, false);

    public static Period OfYear(int year) => new(new Month(year, 1), true);

    /// <summary>
    /// The period an address says, "2027-03" or "2027"; null for anything else, and for a year after
    /// <see cref="MaxYear"/>.
    /// </summary>
    public static Period? Parse(string? text)
    {
        if (text is null) return null;

        if (text.Length == 4 && NumberOf(text) is >= 1 and <= MaxYear and var year) return OfYear(year);

        if (text.Length != 7 || text[4] != '-') return null;

        return NumberOf(text[..4]) is >= 1 and <= MaxYear and var ofYear && NumberOf(text[5..]) is >= 1 and <= 12 and var month ? Of(new Month(ofYear, month)) : null;
    }

    /// <summary>
    /// The month so many months on, or the year so many years on; back, with a number below zero.
    /// </summary>
    public Period Step(int by) => IsYear ? OfYear(Year + by) : Of(First.AddMonths(by));

    public override string ToString() => IsYear ? First.ToString()[..4] : First.ToString();

    // Digits alone: no sign, no space and no separator.
    private static int? NumberOf(string digits) =>
        int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
}