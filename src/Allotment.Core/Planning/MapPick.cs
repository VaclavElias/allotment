namespace Allotment.Core;

/// <summary>
/// The box of a map that was pressed, with what is connected to it: what leads to it and what it leads to,
/// found by following the lines both ways. Each of the two holds the box itself.
/// </summary>
/// <param name="Key">The key of the box that was pressed.</param>
/// <param name="Before">The keys of the boxes money reaches it from, and its own.</param>
/// <param name="After">The keys of the boxes its money reaches, and its own.</param>
public sealed record MapPick(string Key, IReadOnlySet<string> Before, IReadOnlySet<string> After)
{
    /// <summary>
    /// True for the box that was pressed and for every box connected to it.
    /// </summary>
    public bool Holds(string boxKey) => Before.Contains(boxKey) || After.Contains(boxKey);

    /// <summary>
    /// True for a line on the way to the box that was pressed, or on the way from it.
    /// </summary>
    public bool Holds(MapLink link)
    {
        ArgumentNullException.ThrowIfNull(link);

        return (Before.Contains(link.From) && Before.Contains(link.To)) || (After.Contains(link.From) && After.Contains(link.To));
    }
}