namespace Allotment.Services;

/// <summary>
/// A planned line's version stands for the line with its shares (Q36). The database gives a row a new version
/// when the row itself is written, so whoever changes a line's shares and not the line writes the line's row
/// with them, in the same transaction: a save that was shown the line as it was then finds another version
/// and stores nothing.
/// </summary>
internal static class LineVersion
{
    /// <summary>
    /// Writes the rows of these lines as they are, which moves their versions. It comes before the shares
    /// are changed, as a save writes the line's row first, so the two wait for each other in one order.
    /// </summary>
    internal static Task<int> MoveAsync(IQueryable<PlannedLine> lines, CancellationToken token) =>
        lines.ExecuteUpdateAsync(change => change.SetProperty(line => line.Name, line => line.Name), token);
}