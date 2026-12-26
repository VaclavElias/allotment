using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Says in words what an allotment rule gives and in which months, as in "10% of the month's income, from
/// January 2027".
/// </summary>
internal static class RuleText
{
    internal static string Of(AllotmentRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        var text = $"{Gives(rule)}, from {rule.FromMonth.Name}";

        return rule.UntilMonth is { } until ? $"{text}, until {until.Name}" : text;
    }

    /// <summary>
    /// What a kind of rule gives, for a choice of kinds.
    /// </summary>
    internal static string Of(AllotmentRuleKind kind) => kind switch
    {
        AllotmentRuleKind.Needs => "What its commitments need",
        AllotmentRuleKind.Fixed => "An amount each month",
        AllotmentRuleKind.Percentage => "A part of the income",
        _ => "What reaches its target"
    };

    /// <summary>
    /// What a rule gives, in the few words a drawing has room for, as in "10% of income".
    /// </summary>
    internal static string Short(AllotmentRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule.Kind switch
        {
            AllotmentRuleKind.Fixed when rule.Amount is { } amount && rule.Currency is { } currency => $"{new Money(amount, currency)} a month",
            AllotmentRuleKind.Percentage when rule.Percentage is { } percentage => $"{percentage.ToString("0.####", CultureInfo.InvariantCulture)}% of income",
            AllotmentRuleKind.Needs => "What it needs",
            _ => "To its target"
        };
    }

    private static string Gives(AllotmentRule rule) => rule.Kind switch
    {
        AllotmentRuleKind.Fixed when rule.Amount is { } amount && rule.Currency is { } currency => $"{new Money(amount, currency)} each month",
        AllotmentRuleKind.Percentage when rule.Percentage is { } percentage => $"{percentage.ToString("0.####", CultureInfo.InvariantCulture)}% of the month's income",
        AllotmentRuleKind.Needs => "What its commitments need, spread evenly over the months",
        _ => "What brings it to its target by the target's month"
    };
}