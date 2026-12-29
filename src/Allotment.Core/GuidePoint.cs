namespace Allotment.Core;

/// <summary>
/// One point of the guide under a table: a row or an area of the table by its name, and what it says. Where
/// there is one to give, an example worked out of the amounts the table itself shows, of the month the guide
/// is about, and what the table's last column, Total, says of the same.
/// </summary>
/// <param name="Key">What tells the point from the others, and from the row that was pressed.</param>
/// <param name="Name">The row or the area, as the table calls it.</param>
/// <param name="Text">What it says, in a sentence or two.</param>
public sealed record GuidePoint(string Key, string Name, string Text)
{
    /// <summary>
    /// The example, of the guide's month.
    /// </summary>
    public string? Example { get; init; }

    /// <summary>
    /// What the Total column says of it.
    /// </summary>
    public string? Total { get; init; }
}