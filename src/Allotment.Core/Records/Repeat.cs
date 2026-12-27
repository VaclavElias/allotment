namespace Allotment.Core;

/// <summary>
/// Something the records say repeats and the plan has no line for (D49): what a planned line made of it
/// starts with. It is offered and never made here.
/// </summary>
/// <param name="Kind">An income for money in, a commitment for money out.</param>
/// <param name="Words">The words the records' descriptions share, which a rule for them looks for.</param>
/// <param name="Amount">The amount, above zero: the last one seen.</param>
/// <param name="Currency">The currency of the records' account.</param>
/// <param name="IntervalMonths">How many months lie between two of them.</param>
/// <param name="StartsOn">The first date: the month of the first record, on the day most of them came on.</param>
/// <param name="Records">The records it was seen with, the oldest first.</param>
/// <param name="PlotId">The plot the records were given to, where it is one and the same and the user sees every part of theirs; null otherwise.</param>
public sealed record Repeat(PlannedLineKind Kind, string Words, decimal Amount, string Currency, int IntervalMonths, DateOnly StartsOn, IReadOnlyList<RepeatedRecord> Records, int? PlotId)
{
    /// <summary>
    /// A name for the line, made of the words.
    /// </summary>
    public string Name => Repeats.NameOf(Words);

    /// <summary>
    /// The day of the last record.
    /// </summary>
    public DateOnly LastDate => Records[^1].Date;

    /// <summary>
    /// What it comes to in a year.
    /// </summary>
    public decimal AYear => Amount * 12 / IntervalMonths;
}