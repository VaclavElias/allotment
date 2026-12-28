namespace Allotment.Domain;

/// <summary>
/// The part of a record that is given to one plot, which can be a plot of another pool than the record's.
/// </summary>
public class RecordShare
{
    public int RecordId { get; set; }

    public Record? Record { get; set; }

    public int PlotId { get; set; }

    public Plot? Plot { get; set; }

    /// <summary>
    /// The share's weight: its parts over the parts of all the record's shares. What the share comes to is
    /// not stored: it is worked out over all the parts (<c>Shares.Split</c>).
    /// </summary>
    public decimal Parts { get; set; } = 1;
}