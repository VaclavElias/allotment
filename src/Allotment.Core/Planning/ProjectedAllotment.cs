namespace Allotment.Core;

/// <summary>
/// What a rule moved in one month: taken from its pool in that pool's currency, and given to its plot in the
/// currency of the plot's pool. The two differ only when the currencies do.
/// <para>
/// The projection names both ends. A page is handed it through <see cref="SeenWith"/>, which leaves out the
/// end the user has no access to and keeps one amount, that of the end the user sees: of money from another
/// pool what arrives, and of money to a plot of another pool what leaves (D66).
/// </para>
/// </summary>
/// <param name="RuleId">The rule's id.</param>
/// <param name="FromPoolId">The pool the rule takes from; null where the user has no access to it.</param>
/// <param name="PlotId">The plot the rule gives to; null where the user has no access to its pool.</param>
/// <param name="ToPoolId">The pool of that plot; null where the plot is.</param>
/// <param name="Taken">What left the pool the rule takes from.</param>
/// <param name="Given">What the plot was given.</param>
public sealed record ProjectedAllotment(int RuleId, int? FromPoolId, int? PlotId, int? ToPoolId, decimal Taken, decimal Given)
{
    /// <summary>
    /// The allotment as somebody with access to these pools is handed it.
    /// </summary>
    public ProjectedAllotment SeenWith(IReadOnlySet<int> poolIds)
    {
        ArgumentNullException.ThrowIfNull(poolIds);

        var seesSource = FromPoolId is { } from && poolIds.Contains(from);
        var seesPlot = ToPoolId is { } to && poolIds.Contains(to);

        return (seesSource, seesPlot) switch
        {
            (true, true) => this,
            (true, false) => this with { PlotId = null, ToPoolId = null, Given = Taken },
            (false, true) => this with { FromPoolId = null, Taken = Given },
            _ => this with { FromPoolId = null, PlotId = null, ToPoolId = null }
        };
    }
}