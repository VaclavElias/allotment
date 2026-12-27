namespace Allotment.Web.Components.Shared;

/// <summary>
/// What a rule moved in a month, at both of its ends: taken from the pool that gives, and given to the plot,
/// each in the currency of its own pool. The two are the same money, and differ only when the currencies do.
/// </summary>
/// <param name="Taken">What left the pool the rule takes from, in that pool's currency.</param>
/// <param name="Given">What the plot was given, in the currency of the plot's pool.</param>
public readonly record struct MovedAmounts(Money Taken, Money Given)
{
    /// <summary>
    /// The money crossed from one currency into another, so the two amounts are worth showing together.
    /// </summary>
    public bool IsInTwoCurrencies => Taken.Currency != Given.Currency;

    /// <summary>
    /// What a rule moved, out of a month's allotments. A rule that did not hold in the month moved nothing.
    /// Where the user has no access to one end of the rule, both amounts are that of the end the user sees,
    /// as the allotments are handed (<see cref="ProjectedAllotment.SeenWith"/>), in that end's currency; null
    /// for a rule that came with neither end.
    /// </summary>
    public static MovedAmounts? Of(RuleSummary rule, IEnumerable<ProjectedAllotment> allotments)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(allotments);

        if ((rule.From ?? rule.To) is not { } seen) return null;

        decimal taken = 0, given = 0;

        foreach (var allotment in allotments)
        {
            if (allotment.RuleId != rule.Id) continue;

            taken += allotment.Taken;
            given += allotment.Given;
        }

        return new MovedAmounts(new Money(taken, (rule.From ?? seen).Currency), new Money(given, (rule.To ?? seen).Currency));
    }
}