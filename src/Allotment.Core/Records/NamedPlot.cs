namespace Allotment.Core;

/// <summary>
/// A plot as a row names it, read for a user who sees it: its name and its colour, for its leaf, with its pool
/// and that pool's name, for a row of another pool. A plot of a pool the user has no access to is never one:
/// of such a plot a row says "another pool" and no more (D66).
/// </summary>
public sealed record NamedPlot(int Id, int PoolId, string Name, string PoolName, Colour? Colour)
{
    /// <summary>
    /// The name as a row of a pool says it: with the plot's own pool before it where that is another.
    /// </summary>
    public string NameIn(int poolId) => PoolId == poolId ? Name : $"{PoolName}: {Name}";
}