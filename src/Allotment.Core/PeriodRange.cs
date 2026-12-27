namespace Allotment.Core;

/// <summary>
/// The months and the years a drawing or a table can show, with the month it is now: what is asked for is
/// brought within them, and the arrows above it step through them. The years can reach further than the
/// months, as those of a plan do, whose year is added up from where it starts.
/// </summary>
public sealed record PeriodRange
{
    /// <summary>
    /// The months from a first to a last, and the years those are of unless others are said.
    /// </summary>
    public PeriodRange(Month first, Month last, Month now, int? firstYear = null, int? lastYear = null)
    {
        First = first;
        Last = last < first ? first : last;
        Now = now;
        FirstYear = firstYear ?? First.Year;
        LastYear = Math.Max(FirstYear, lastYear ?? Last.Year);
    }

    public Month First { get; }

    public Month Last { get; }

    public Month Now { get; }

    public int FirstYear { get; }

    public int LastYear { get; }

    /// <summary>
    /// What is asked for, as near as there is one to show: a year among the years, a month among the months.
    /// </summary>
    public Period Within(Period asked) => asked.IsYear ? Period.OfYear(Math.Clamp(asked.Year, FirstYear, LastYear)) : Period.Of(Within(asked.First));

    public Month Within(Month month) => month < First ? First : month > Last ? Last : month;

    /// <summary>
    /// True where there is a month or a year so many steps on from the one shown, or back.
    /// </summary>
    public bool CanStep(Period shown, int by) => shown.IsYear
        ? shown.Year + by >= FirstYear && shown.Year + by <= LastYear
        : by >= shown.First.MonthsUntil(First) && by <= shown.First.MonthsUntil(Last);

    /// <summary>
    /// The month or the year so many steps on from the one shown; the one shown where there is none.
    /// </summary>
    public Period Step(Period shown, int by) => CanStep(shown, by) ? shown.Step(by) : shown;

    /// <summary>
    /// True where this month, or this year, is one that can be shown.
    /// </summary>
    public bool CanGoToNow(bool isYear) => isYear ? Now.Year >= FirstYear && Now.Year <= LastYear : Now >= First && Now <= Last;

    public bool IsAtNow(Period shown) => shown.IsYear ? shown.Year == Now.Year : shown.First == Now;

    /// <summary>
    /// This month, or this year.
    /// </summary>
    public Period AtNow(bool isYear) => isYear ? Period.OfYear(Now.Year) : Period.Of(Now);

    /// <summary>
    /// The year of what is shown, as near as there is one.
    /// </summary>
    public Period AsYear(Period shown) => Within(Period.OfYear(shown.Year));

    /// <summary>
    /// A month of what is shown, as near as there is one: this month of this year, the last of a year that
    /// is over and the first of a year to come.
    /// </summary>
    public Period AsMonth(Period shown)
    {
        if (!shown.IsYear) return Within(shown);

        var month = shown.Year == Now.Year ? Now : new Month(shown.Year, shown.Year < Now.Year ? 12 : 1);

        return Period.Of(Within(month));
    }
}