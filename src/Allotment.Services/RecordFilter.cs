using Allotment.Domain.Records;

namespace Allotment.Services;

/// <summary>
/// Which records of a pool's accounts are asked for: those of one month or of every month, all of them or
/// only those nobody explained, money in, money out or both, and of these the ones a search finds.
/// </summary>
public sealed record RecordFilter
{
    /// <summary>
    /// The month the records are of; null for every month, of which the newest are given,
    /// <see cref="RecordService.MostShown"/> at most.
    /// </summary>
    public Month? Month { get; init; }

    /// <summary>
    /// True for the records that are not explained yet, alone.
    /// </summary>
    public bool IsUnexplained { get; init; }

    /// <summary>
    /// Money in alone, money out alone, or both.
    /// </summary>
    public RecordDirection Direction { get; init; }

    /// <summary>
    /// What was typed to search with, or null: a record is found when each of the words
    /// (<see cref="RecordSearch.Words"/>) is in its description, in its note, in the name of the planned line
    /// it pays or of a plot it is given to, or is its amount, and its amount is within each of the limits
    /// (<see cref="RecordSearch.Limits"/>). Case and accents make no difference.
    /// </summary>
    public string? Search { get; init; }
}