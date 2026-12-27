using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Says in words what an allotment rule gives and in which months, as in "10% of the month's income, from
/// January 2027". Of a rule of a pool the user has no access to it says only that it is one: its formula is
/// not handed out (D66).
/// </summary>
internal static class RuleText
{
    /// <summary>
    /// What stands in the place of the formula of a rule of a pool the user has no access to.
    /// </summary>
    internal const string Elsewhere = "An allotment of another pool";

    internal static string Of(RuleSummary rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        if (rule.Formula is not { } formula) return Elsewhere;

        var text = $"{Gives(formula)}, from {formula.From.Name}";

        return formula.Until is { } until ? $"{text}, until {until.Name}" : text;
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
    internal static string Short(RuleSummary rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule.Formula switch
        {
            null => "From another pool",
            { Kind: AllotmentRuleKind.Fixed, Amount: { } amount } => $"{amount} a month",
            { Kind: AllotmentRuleKind.Percentage, Percentage: { } percentage } => $"{percentage.ToString("0.####", CultureInfo.InvariantCulture)}% of income",
            { Kind: AllotmentRuleKind.Needs } => "What it needs",
            _ => "To its target"
        };
    }

    private static string Gives(RuleFormula formula) => formula switch
    {
        { Kind: AllotmentRuleKind.Fixed, Amount: { } amount } => $"{amount} each month",
        { Kind: AllotmentRuleKind.Percentage, Percentage: { } percentage } => $"{percentage.ToString("0.####", CultureInfo.InvariantCulture)}% of the month's income",
        { Kind: AllotmentRuleKind.Needs } => "What its commitments need, spread evenly over the months",
        _ => "What brings it to its target by the target's month"
    };
}