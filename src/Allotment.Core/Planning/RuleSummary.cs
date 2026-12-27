namespace Allotment.Core;

/// <summary>
/// An allotment rule as a page is handed it, read for the signed-in user: the pool it takes from, the plot it
/// gives to and what it gives, each as far as that user has access to it. A rule of a pool the user has no
/// access to reaches a page by the plot of the user's it gives to: it comes with neither its pool nor its
/// formula, and a page says "another pool" and what arrives. A rule of the user's that gives to a plot of a
/// pool the user has no access to comes without that plot (Q43).
/// </summary>
public sealed record RuleSummary
{
    /// <summary>
    /// The rule's own id, by which a list tells its rows apart and a month's allotments name the rule.
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// The pool the rule takes from; null where the user has no access to it.
    /// </summary>
    public NamedPool? From { get; init; }

    /// <summary>
    /// The plot the rule gives to; null where it is a plot of a pool the user has no access to.
    /// </summary>
    public NamedPlot? Plot { get; init; }

    /// <summary>
    /// The pool of the plot the rule gives to, for the currency of what arrives; null where the plot is.
    /// </summary>
    public NamedPool? To { get; init; }

    /// <summary>
    /// What the rule gives and in which months; null where <see cref="From"/> is.
    /// </summary>
    public RuleFormula? Formula { get; init; }

    /// <summary>
    /// True for a rule that takes from the pool: false for a rule of another pool that gives to one of its plots.
    /// </summary>
    public bool TakesFrom(int poolId) => From?.Id == poolId;
}