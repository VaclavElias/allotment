namespace Allotment.Domain;

/// <summary>
/// The part of a commitment that goes out of one plot, which can be a plot of another pool than the line's.
/// </summary>
public class PlannedLineShare
{
    public int PlannedLineId { get; set; }

    public PlannedLine? Line { get; set; }

    public int PlotId { get; set; }

    public Plot? Plot { get; set; }

    /// <summary>
    /// The share's weight: its parts over the parts of all the line's shares. Two shares of 2 and 1 are two
    /// thirds and one third. What the share comes to is not stored: it is worked out over all the parts
    /// (<c>Shares.Split</c>).
    /// </summary>
    public decimal Parts { get; set; } = 1;
}