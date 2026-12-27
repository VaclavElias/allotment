namespace Allotment.Core;

/// <summary>
/// A line of the map of a pool's plan, from the box money leaves to the box it reaches, each by its key.
/// </summary>
/// <param name="From">The key of the box it starts at.</param>
/// <param name="To">The key of the box it ends at.</param>
/// <param name="Colour">The colour of the plot or the pool it belongs to.</param>
public sealed record MapLink(string From, string To, Colour? Colour);