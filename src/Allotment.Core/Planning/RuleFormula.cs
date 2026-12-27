namespace Allotment.Core;

/// <summary>
/// What an allotment rule gives and in which months: its kind with the amount or the percentage the kind
/// takes. A user is handed it of a rule of a pool that user has access to, and never of another: a quarter of
/// the income beside what it came to says the income (D66).
/// </summary>
/// <param name="Kind">What the rule gives: what the plot needs, an amount, a part of the income, or what reaches the target.</param>
/// <param name="Amount">What a fixed rule gives each month; null for another kind.</param>
/// <param name="Percentage">The part of the month's income a percentage rule gives, 10 for a tenth; null for another kind.</param>
/// <param name="From">The first month the rule is in force.</param>
/// <param name="Until">The last month it is in force; null while it has no end.</param>
public sealed record RuleFormula(AllotmentRuleKind Kind, Money? Amount, decimal? Percentage, Month From, Month? Until);