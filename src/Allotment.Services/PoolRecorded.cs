using Allotment.Domain.Records;

namespace Allotment.Services;

/// <summary>
/// What the records of a pool's accounts say of some months, in one currency.
/// </summary>
/// <param name="Currency">The currency the amounts are in.</param>
/// <param name="Months">The months asked for that have a record, the earliest first; none when a rate is missing.</param>
/// <param name="LineNames">The names of the planned incomes the months name, by the line's id.</param>
/// <param name="Plots">
/// The plots the months name that the user sees, each with its pool. A plot that is named by its id and is
/// not here is one of a pool the user has no access to.
/// </param>
/// <param name="First">The month of the pool's earliest record, of all it has; null when it has none.</param>
/// <param name="Last">The month of its latest record.</param>
/// <param name="Rates">The rates the amounts of accounts in another currency were converted with.</param>
/// <param name="ConvertedFrom">The currencies of the accounts whose amounts were converted.</param>
/// <param name="MissingRate">The currency a sum needed a rate for and found none; null when the months are there.</param>
public sealed record PoolRecorded(string Currency, IReadOnlyList<RecordedMonth> Months, IReadOnlyDictionary<int, string> LineNames, IReadOnlyList<Plot> Plots, Month? First, Month? Last, RatesInUse Rates, IReadOnlyList<string> ConvertedFrom, string? MissingRate = null)
{
    /// <summary>
    /// All the months as one.
    /// </summary>
    public RecordedSums Sums { get; } = RecordedSums.Of(Months.Select(month => month.Sums));
}