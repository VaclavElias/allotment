namespace Allotment.Core;

/// <summary>
/// A planned line as a page is handed it, read for the signed-in user: an income of a pool, or a commitment
/// with the parts of the plots that user sees. A commitment of a pool the user has no access to reaches a
/// page by its part in a plot of the user's: it comes with its name and those parts, and with neither its
/// pool nor its whole amount (Q43).
/// </summary>
public sealed record LineSummary
{
    public required int Id { get; init; }

    /// <summary>
    /// The line's pool; null where the user has no access to it, of which a page says "another pool".
    /// </summary>
    public NamedPool? Pool { get; init; }

    public required PlannedLineKind Kind { get; init; }

    public required string Name { get; init; }

    /// <summary>
    /// The line's amount each time it falls, in its own currency. Of a line of a pool the user has no access
    /// to it is what goes out of the plots the user sees, and not the whole.
    /// </summary>
    public required Money Amount { get; init; }

    public required Schedule Schedule { get; init; }

    /// <summary>
    /// The parts of a commitment, those of plots the user sees, in the order of the plots' ids. An income has none.
    /// </summary>
    public IReadOnlyList<PlotPart> Parts { get; init; } = [];

    /// <summary>
    /// True where a part of the line goes out of a plot of a pool the user has no access to: how the line is
    /// divided is then not the user's to change (Q46).
    /// </summary>
    public bool HasPartElsewhere { get; init; }

    /// <summary>
    /// The line's version as it was read, which a save names (<c>PlannedLineService.UpdateAsync</c>).
    /// </summary>
    public required byte[] Version { get; init; }

    /// <summary>
    /// The line as <see cref="LineOffers"/> looks at it, to find the line a record looks like the payment of.
    /// </summary>
    public CandidateLine Candidate => new(Id, Name, Kind, Amount, Schedule);

    /// <summary>
    /// True for a line of the pool: false for a commitment of another pool that goes out of one of its plots.
    /// </summary>
    public bool IsOf(int poolId) => Pool?.Id == poolId;

    /// <summary>
    /// What goes out of one plot each time the line falls; null where the plot is not among the parts.
    /// </summary>
    public Money? PartOf(int plotId) => Parts.FirstOrDefault(part => part.PlotId == plotId) is { } part ? new Money(part.Amount, Amount.Currency) : null;
}