namespace Allotment.Core;

/// <summary>
/// The box of a map that was pressed, with what is connected to it: what leads to it and what it leads to,
/// found by following the lines both ways. Each of the two holds the box itself.
/// </summary>
/// <param name="Key">The key of the box that was pressed.</param>
/// <param name="BoxesBefore">The keys of the boxes money reaches it from, and its own.</param>
/// <param name="BoxesAfter">The keys of the boxes its money reaches, and its own.</param>
public sealed record MapPick(string Key, IReadOnlySet<string> BoxesBefore, IReadOnlySet<string> BoxesAfter)
{
    /// <summary>
    /// True for the box that was pressed and for every box connected to it.
    /// </summary>
    public bool Holds(string boxKey) => BoxesBefore.Contains(boxKey) || BoxesAfter.Contains(boxKey);

    /// <summary>
    /// True for a line on the way to the box that was pressed, or on the way from it.
    /// </summary>
    public bool Holds(MapLink link)
    {
        ArgumentNullException.ThrowIfNull(link);

        return (BoxesBefore.Contains(link.From) && BoxesBefore.Contains(link.To)) || (BoxesAfter.Contains(link.From) && BoxesAfter.Contains(link.To));
    }
}