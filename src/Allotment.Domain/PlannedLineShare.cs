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
    /// thirds and one third.
    /// </summary>
    public decimal Parts { get; set; } = 1;

    /// <summary>
    /// The share's amount, in the line's currency. It is not stored: a service works it out from the parts
    /// of all the line's shares, so that they add up to the line's amount.
    /// </summary>
    public decimal Amount { get; set; }
}