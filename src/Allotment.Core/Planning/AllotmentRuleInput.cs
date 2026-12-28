namespace Allotment.Core;

/// <summary>
/// What a user says about an allotment rule, new or changed: the plot it gives to, how it works out what it
/// gives and the months it is in force.
/// </summary>
public sealed record AllotmentRuleInput
{
    private const string FixedAmount = "A fixed rule gives an amount above zero each month.";

    /// <summary>
    /// The plot the rule gives to. Null only in a change, which then leaves the rule with the plot it has: a
    /// rule can give to a plot of a pool the user has no access to, and a page is not handed such a plot.
    /// </summary>
    public required int? PlotId { get; init; }

    public required AllotmentRuleKind Kind { get; init; }

    /// <summary>
    /// What a fixed rule gives each month, in <see cref="Currency"/>; left out of every other kind.
    /// </summary>
    public decimal? Amount { get; init; }

    public string? Currency { get; init; }

    /// <summary>
    /// The part of the pool's income of the month that a percentage rule gives, 10 for a tenth; left out of
    /// every other kind.
    /// </summary>
    public decimal? Percentage { get; init; }

    public required Month FromMonth { get; init; }

    /// <summary>
    /// The last month the rule is in force; null while it has no end.
    /// </summary>
    public Month? UntilMonth { get; init; }

    /// <summary>
    /// The sentence that says why this cannot be a rule, or null where it can: a fixed rule with no amount
    /// above zero once it is rounded or with a currency that is not offered, a percentage that is not above
    /// 0 and at most 100, and a last month before the first. That a plot has one rule that gives what its
    /// commitments need is the database's to say, and <c>AllotmentRuleService</c> asks it.
    /// </summary>
    public string? Refusal()
    {
        if (Kind == AllotmentRuleKind.Fixed)
        {
            if (Amount is not > 0) return FixedAmount;

            if (Currencies.Refusal(Currency) is { } currency) return currency;

            if (Currencies.Round(Amount.Value, Currency ?? Currencies.Euro) <= 0) return FixedAmount;
        }

        if (Kind == AllotmentRuleKind.Percentage && Percentage is not (> 0 and <= 100)) return "A percentage rule gives more than 0 and at most 100 per cent of the month's income.";

        return UntilMonth < FromMonth ? "A rule's last month is not before its first." : null;
    }
}