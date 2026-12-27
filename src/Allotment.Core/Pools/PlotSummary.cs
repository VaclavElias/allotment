namespace Allotment.Core;

/// <summary>
/// A plot as a page is handed it, read for the signed-in user: what it is called, when it starts and with
/// what, what it saves towards, and of its pool the name, the colour and the currency its amounts are in. It
/// is read for one user and never stored, and whether that user may change it is said here.
/// </summary>
public sealed record PlotSummary
{
    public required int Id { get; init; }

    public required int PoolId { get; init; }

    public required string Name { get; init; }

    public Colour? Colour { get; init; }

    /// <summary>
    /// The month the plot starts in, with <see cref="OpeningBalance"/> in it.
    /// </summary>
    public required Month StartsOn { get; init; }

    public decimal OpeningBalance { get; init; }

    /// <summary>
    /// What the plot saves towards, by <see cref="TargetMonth"/>; null while it has no target.
    /// </summary>
    public decimal? Target { get; init; }

    public Month? TargetMonth { get; init; }

    public required string PoolName { get; init; }

    public Colour? PoolColour { get; init; }

    /// <summary>
    /// The currency of the plot's pool, which the plot's amounts are in.
    /// </summary>
    public required string Currency { get; init; }

    /// <summary>
    /// True for the owner and the editors of the plot's pool.
    /// </summary>
    public bool CanEdit { get; init; }

    /// <summary>
    /// The plot as a row names it.
    /// </summary>
    public NamedPlot Named => new(Id, PoolId, Name, PoolName, Colour);
}