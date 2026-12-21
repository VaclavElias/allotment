namespace Allotment.Domain;

/// <summary>
/// How an allotment rule works out what it gives its plot each month.
/// </summary>
public enum AllotmentRuleKind
{
    /// <summary>
    /// What the plot's commitments need, each spread evenly over its interval.
    /// </summary>
    Needs,

    /// <summary>
    /// The rule's amount.
    /// </summary>
    Fixed,

    /// <summary>
    /// The rule's percentage of the pool's income of the month.
    /// </summary>
    Percentage,

    /// <summary>
    /// What brings the plot to its target by its month, counted again each month from what it holds.
    /// </summary>
    Target
}