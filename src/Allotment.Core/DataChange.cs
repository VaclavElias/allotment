namespace Allotment.Core;

/// <summary>
/// What of the signed-in user's data changed, as <see cref="ChangeNotifier"/> says it.
/// </summary>
public enum DataChange
{
    /// <summary>
    /// A pool was created, renamed, coloured, moved or deleted, or the user joined one or left it.
    /// </summary>
    Pools,

    /// <summary>
    /// A plot was created, changed, moved or deleted.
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