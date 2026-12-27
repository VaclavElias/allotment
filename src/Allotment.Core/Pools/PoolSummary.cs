namespace Allotment.Core;

/// <summary>
/// A pool as a page is handed it, read for the signed-in user: what it is called, its currency, when its plan
/// starts and with what, its plots in their order where they were asked for, and what that user may do in it.
/// It is read for one user and never stored.
/// </summary>
public sealed record PoolSummary
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public required string Currency { get; init; }

    public Colour? Colour { get; init; }

    /// <summary>
    /// The month the pool's plan starts in, with <see cref="OpeningRemainder"/> not allotted.
    /// </summary>
    public required Month StartsOn { get; init; }

    public decimal OpeningRemainder { get; init; }

    /// <summary>
    /// What the signed-in user is in the pool: its owner, an editor or a viewer.
    /// </summary>
    public required PoolRole Role { get; init; }

    /// <summary>
    /// The pool's plots, in their order; none where the pool was read without them, as for the sidebar.
    /// </summary>
    public IReadOnlyList<PlotSummary> Plots { get; init; } = [];

    /// <summary>
    /// True for the owner and the editors: they change what is in the pool.
    /// </summary>
    public bool CanEdit => Role >= PoolRole.Editor;

    /// <summary>
    /// True for the owner, who alone renames, colours, shares and deletes the pool.
    /// </summary>
    public bool IsOwner => Role == PoolRole.Owner;

    /// <summary>
    /// The pool as a row names it.
    /// </summary>
    public NamedPool Named => new(Id, Name, Currency, Colour);
}