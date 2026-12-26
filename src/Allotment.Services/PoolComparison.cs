using Allotment.Domain.Records;

namespace Allotment.Services;

/// <summary>
/// A year of a pool, its plan beside its records, in one currency.
/// </summary>
/// <param name="Pool">The pool, with its plots in their order and what the user may do in it.</param>
/// <param name="Currency">The currency the amounts are in.</param>
/// <param name="Year">The year.</param>
/// <param name="Months">The twelve months of the year; none when a rate is missing.</param>
/// <param name="Now">The month it is now: a month after it has not begun.</param>
/// <param name="Recorded">
/// What the records say of the year, with the months of the pool's earliest and latest record of all and the
/// rates the amounts of accounts in another currency were converted with.
/// </param>
/// <param name="IncomeNames">The names of the pool's planned incomes, by the line's id, for the incomes the months name.</param>
/// <param name="MissingRate">The currency a sum needed a rate for and found none; null when the months are there.</param>
public sealed record PoolComparison(Pool Pool, string Currency, int Year, IReadOnlyList<ComparedMonth> Months, Month Now, PoolRecorded Recorded, IReadOnlyDictionary<int, string> IncomeNames, string? MissingRate = null)
{
    /// <summary>
    /// The amounts are not in the pool's own currency: they are to look at.
    /// </summary>
    public bool IsConverted => Currency != Pool.Currency;

    /// <summary>
    /// The months of the year that have begun, as one: a month ahead has no record to set its plan beside.
    /// </summary>
    public ComparedSums SoFar { get; } = ComparedSums.Of(Months.Where(month => month.Month <= Now).Select(month => month.Sums));

    /// <summary>
    /// Of the months that have begun, those the plan says something of, as one: what a total is marked by, so
    /// that the records of a month before the plan started are not held against it.
    /// </summary>
    public ComparedSums PlannedSoFar { get; } = ComparedSums.Of(Months.Where(month => month.Month <= Now && month.Sums.IsPlanned).Select(month => month.Sums));
}