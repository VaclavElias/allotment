using Allotment.Domain.Planning;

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
    /// What a rule moved, out of a month's allotments; null when the rule came without its pool or its plot's
    /// pool, whose currencies the amounts are in. A rule that did not hold in the month moved nothing.
    /// </summary>
    public static MovedAmounts? Of(AllotmentRule rule, IEnumerable<ProjectedAllotment> allotments)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(allotments);

        if (rule.Pool is not { } from || rule.Plot?.Pool is not { } to) return null;

        decimal taken = 0, given = 0;

        foreach (var allotment in allotments)
        {
            if (allotment.RuleId != rule.Id) continue;

            taken += allotment.Taken;
            given += allotment.Given;
        }

        return new MovedAmounts(new Money(taken, from.Currency), new Money(given, to.Currency));
    }
}