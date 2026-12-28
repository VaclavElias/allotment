namespace Allotment.Core;

/// <summary>
/// A box of the map of a pool's plan: an income, a pool, a plot or a commitment, with where it stands.
/// </summary>
/// <param name="Key">What tells the box from the others, and what a line names it by.</param>
/// <param name="Name">What it is called.</param>
/// <param name="Note">What stands under its name first: what it is.</param>
/// <param name="Column">The column it stands in.</param>
/// <param name="Row">How far down its column it stands, counted in rows from 0; a half where it stands in the middle of the rows beside it.</param>
/// <param name="Colour">The colour a user gave to the pool or the plot it stands for.</param>
/// <param name="LeadsTo">Where its name leads; null for what the user has no access to.</param>
public sealed record MapBox(string Key, string Name, string Note, MapColumn Column, double Row, Colour? Colour = null, Destination? LeadsTo = null)
{
    /// <summary>
    /// How many records it has, in words, after what it is; null for none.
    /// </summary>
    public string? Records { get; init; }

    /// <summary>
    /// Where its records are listed; null where no list shows them alone.
    /// </summary>
    public Destination? RecordsLeadTo { get; init; }

    /// <summary>
    /// How many rules explain a record as it, in words, last; null for none.
    /// </summary>
    public string? RecordRules { get; init; }

    /// <summary>
    /// All that stands under its name, as one text: what it is, its records and its record rules.
    /// </summary>
    public string Text => string.Join(" \u00B7 ", new[] { Note, Records, RecordRules }.Where(part => part is not null));
}