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
    /// The share's weight: its parts over the parts of all the record's shares.
    /// </summary>
    public decimal Parts { get; set; } = 1;

    /// <summary>
    /// The share's amount, in the account's currency. It is not stored: a service works it out from the parts
    /// of all the record's shares, so that they add up to the record's amount.
    /// </summary>
    public decimal Amount { get; set; }
}