namespace Allotment.Core;

/// <summary>
/// What of the signed-in user's data changed, as <see cref="ChangeNotifier"/> says it.
/// </summary>
public enum DataChange
{
    /// <summary>
    /// A pool was created, renamed, coloured or deleted, or where its plan starts was changed.
    /// </summary>
    Pools,

    /// <summary>
    /// A plot was created, changed or deleted.
    /// </summary>
    Plots,

    /// <summary>
    /// A planned line, one of its shares or an allotment rule was created, changed or deleted, or a balance
    /// a pool or a plot opens with was: whatever shows the months works them out again.
    /// </summary>
    Plan,

    /// <summary>
    /// A planning rate was set or cleared.
    /// </summary>
    Rates,

    /// <summary>
    /// An account at a bank or a record of one was created, changed or deleted. The plan does not follow the
    /// records, so the months are not worked out again.
    /// </summary>
    Records,

    /// <summary>
    /// The currency the user's totals across pools are in was picked: the overview, and a pool that is shown
    /// in it, work their sums out again.
    /// </summary>
    SummaryCurrency
}