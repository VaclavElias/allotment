namespace Allotment.Web.Components.Shared;

/// <summary>
/// Says of a record rule what it looks for and where it leads, as a row of a list shows them.
/// </summary>
internal static class RecordRuleText
{
    /// <summary>
    /// What a row says of a plot of a pool the user has no access to: no name, and no more (D66).
    /// </summary>
    internal const string Elsewhere = "Another pool";

    /// <summary>
    /// Which records the rule is about, as in "Money out".
    /// </summary>
    internal static string Direction(RecordRuleSummary rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule.Direction switch
        {
            RecordDirection.In => "Money in",
            RecordDirection.Out => "Money out",
            _ => "Money in and out"
        };
    }

    /// <summary>
    /// Where the rule leads: the planned line or the plot by its name, a plot of another pool than the
    /// rule's with its pool's name before it, a plot the user does not see as <see cref="Elsewhere"/>, or
    /// the way in words.
    /// </summary>
    internal static string LeadsTo(RecordRuleSummary rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule.Explanation switch
        {
            RecordExplanation.Line => rule.Line?.Name ?? "A planned line",
            RecordExplanation.Plots when rule.Plot is { } plot => plot.NameIn(rule.PoolId),
            RecordExplanation.Plots when rule.IsElsewhere => Elsewhere,
            RecordExplanation.Plots => "A plot",
            RecordExplanation.Income => "Income",
            _ => "Transfer"
        };
    }
}