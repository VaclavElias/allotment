namespace Allotment.Domain.Records;

/// <summary>
/// What a search asks of a record's amount, as in "> 500": the amount typed, without its sign, and how a
/// record's is set against it. A record's amount counts without its sign too, whichever way its money went.
/// </summary>
public sealed record AmountLimit(AmountComparison Comparison, decimal Amount)
{
    /// <summary>
    /// True for an amount the limit lets through.
    /// </summary>
    public bool Holds(decimal amount)
    {
        var size = Math.Abs(amount);

        return Comparison switch
        {
            AmountComparison.More => size > Amount,
            AmountComparison.AtLeast => size >= Amount,
            AmountComparison.Less => size < Amount,
            AmountComparison.AtMost => size <= Amount,
            _ => size == Amount
        };
    }
}