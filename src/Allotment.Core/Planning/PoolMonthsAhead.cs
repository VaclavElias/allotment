namespace Allotment.Core;

/// <summary>
/// The months ahead of a pool as its page holds them: as they were read, with how many were asked for, and as
/// the Months and the Flow tabs are handed them, in the pool's own currency or in another. The same ones are
/// handed over until the months or the currency change, since the Flow tab loads its year anew for new ones.
/// </summary>
public sealed class PoolMonthsAhead
{
    private PoolProjection? _shownIsOf;
    private string? _shownIn;

    /// <summary>
    /// The months as they were read, in the pool's own currency; null while there are none.
    /// </summary>
    public PoolProjection? AsRead { get; private set; }

    /// <summary>
    /// How many months were asked for when they were read: fewer or more may have come.
    /// </summary>
    public int MonthsAsked { get; private set; }

    /// <summary>
    /// The months as they are shown: as they were read, or in the currency that was asked for.
    /// </summary>
    public PoolProjection? Shown { get; private set; }

    /// <summary>
    /// True where the months are there and as many were asked for as are wanted now.
    /// </summary>
    public bool IsOf(int months) => AsRead is not null && MonthsAsked == months;

    /// <summary>
    /// Takes the months as they were read, or none, and shows them in a currency; null for the pool's own.
    /// </summary>
    public void Take(PoolProjection? read, int monthsAsked, string? currency)
    {
        AsRead = read;
        MonthsAsked = monthsAsked;

        ShowIn(currency);
    }

    /// <summary>
    /// Shows the months in a currency; null for the pool's own. What is shown is made anew only where the
    /// months or the currency are others than before.
    /// </summary>
    public void ShowIn(string? currency)
    {
        if (ReferenceEquals(_shownIsOf, AsRead) && _shownIn == currency) return;

        _shownIsOf = AsRead;
        _shownIn = currency;
        Shown = currency is null ? AsRead : AsRead?.In(currency);
    }
}