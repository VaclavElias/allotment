namespace Allotment.Domain;

/// <summary>
/// How much room a row of a list and an item of a card take. The text stays the size it is; what changes is
/// the space around it and the size of the boxes and buttons in the row.
/// </summary>
public enum Density
{
    /// <summary>
    /// The roomy rows Allotment starts with.
    /// </summary>
    Comfortable,

    /// <summary>
    /// A little less room around every row.
    /// </summary>
    Cosy,

    /// <summary>
    /// Rows close together, with smaller boxes and buttons.
    /// </summary>
    Compact,

    /// <summary>
    /// As many rows as fit: hardly any room between them.
    /// </summary>
    Tight
}