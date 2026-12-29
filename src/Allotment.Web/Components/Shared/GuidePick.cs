namespace Allotment.Web.Components.Shared;

/// <summary>
/// The cell that was pressed last in a table with a guide under it (<see cref="TableGuide"/>): its month and
/// its row, which the table marks, the point of the guide that is of the row, and the plot where the row is
/// one's. The guide's examples are of that month and that plot. A plot stays the guide's when a row that is
/// no plot's is pressed after it, so the examples keep to it.
/// </summary>
public sealed class GuidePick
{
    public Month? Month { get; private set; }

    /// <summary>
    /// The point of the guide that is of the row, by its key.
    /// </summary>
    public string? Point { get; private set; }

    public int? PlotId { get; private set; }

    private string? Row { get; set; }

    public void Set(Month month, string row, string? point, int? plotId = null)
    {
        Month = month;
        Row = row;
        Point = point;
        PlotId = plotId ?? PlotId;
    }

    /// <summary>
    /// The month goes back to the one the guide starts with, as when another year or another length is shown.
    /// </summary>
    public void ForgetMonth()
    {
        Month = null;
        Row = null;
    }

    /// <summary>
    /// The classes of a cell: each says under the pointer that it can be pressed, and the one pressed last is marked.
    /// </summary>
    public string ClassAt(Month month, string row) => Month == month && Row == row ? "picks-example table-active" : "picks-example";
}