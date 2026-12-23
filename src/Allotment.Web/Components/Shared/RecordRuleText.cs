using Allotment.Domain.Records;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Says of a record rule what it looks for and where it leads, as a row of a list shows them.
/// </summary>
internal static class RecordRuleText
{
    /// <summary>
    /// Which records the rule is about, as in "Money out".
    /// </summary>
    internal static string Direction(RecordRule rule)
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
    /// rule's with its pool's name before it, or the way in words.
    /// </summary>
    internal static string LeadsTo(RecordRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule.Explanation switch
        {
            RecordExplanation.Line => rule.Line?.Name ?? "A planned line",
            RecordExplanation.Plots when rule.Plot is { } plot => plot.PoolId == rule.PoolId ? plot.Name : $"{plot.Pool?.Name}: {plot.Name}",
            RecordExplanation.Plots => "A plot",
            RecordExplanation.Income => "Income",
            _ => "Transfer"
        };
    }
}