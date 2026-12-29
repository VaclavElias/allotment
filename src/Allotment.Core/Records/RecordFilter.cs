namespace Allotment.Core;

/// <summary>
/// Which records of a pool's accounts are asked for: those of one month or of every month, all of them or
/// only those nobody explained, money in, money out or both, and of these the ones a search finds.
/// </summary>
public sealed record RecordFilter
{
    /// <summary>
    /// The month the records are of; null for every month, of which the newest are given,
    /// <c>RecordQueries.MostShown</c> at most.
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

    /// <summary>
    /// The plot the records are of, by its id, or null: a record is found when it is given to the plot or
    /// pays a commitment that goes out of it. A plot the user does not see finds nothing. A link from a
    /// figure asks so, where a search that is typed names a plot by its name (D59).
    /// </summary>
    public int? PlotId { get; init; }

    /// <summary>
    /// The planned line the records are of, by its id, or null: a record is found when it pays the line, or
    /// is the income the line is.
    /// </summary>
    public int? LineId { get; init; }
}