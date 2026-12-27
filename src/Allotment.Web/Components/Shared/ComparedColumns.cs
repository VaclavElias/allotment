namespace Allotment.Web.Components.Shared;

/// <summary>
/// What a row of a <see cref="ComparedTable{TSums}"/> is told of the table's columns: the month it is now,
/// which month a narrow screen shows, and the currency of the amounts.
/// </summary>
/// <param name="Now">The month it is now: a month after it has not begun.</param>
/// <param name="Shown">The month a narrow screen shows, counted from the first as 0.</param>
/// <param name="Currency">The currency the amounts are in.</param>
/// <param name="IsThisYear">The year is not over yet, and its total is one so far.</param>
public sealed record ComparedColumns(Month Now, int Shown, string Currency, bool IsThisYear)
{
    /// <summary>
    /// The classes of a month's cell: below md every month but the one shown is left out.
    /// </summary>
    public string? Narrow(int index) => index == Shown ? null : "d-none md:d-table-cell";

    public bool IsAhead(Month month) => month > Now;
}