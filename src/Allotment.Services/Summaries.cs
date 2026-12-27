namespace Allotment.Services;

/// <summary>
/// Says the signed-in user's part of what a page is handed, in one place (D51, D66): which plots that user
/// sees, by their names, and which parts of a record. A query reads the rest itself, to what its page needs.
/// A plot of a pool the user has no access to is never read by its name here, so nothing of it can reach a
/// page: of such a plot a read model says "elsewhere" and no more.
/// </summary>
internal static class Summaries
{
    /// <summary>
    /// Those of the plots that the user sees, by their ids, each as a row names it.
    /// </summary>
    internal static async Task<Dictionary<int, NamedPlot>> SeenPlotsAsync(AllotmentDbContext context, int userId, IReadOnlyCollection<int> plotIds, CancellationToken token)
    {
        if (plotIds.Count == 0) return [];

        return await context.Plots.AsNoTracking()
            .VisibleTo(userId)
            .Where(plot => plotIds.Contains(plot.Id))
            .Select(plot => new NamedPlot(plot.Id, plot.PoolId, plot.Name, plot.Pool!.Name, plot.Colour))
            .ToDictionaryAsync(plot => plot.Id, token);
    }

    /// <summary>
    /// The parts of a record as the user sees them. What each comes to is worked out over every part, in the
    /// order of the plots' ids, so that they add up to the record's amount, and only then are the parts of
    /// plots the user does not see left out.
    /// </summary>
    internal static List<RecordPart> PartsOf(decimal amount, string currency, IReadOnlyList<(int PlotId, decimal Parts)> shares, IReadOnlyDictionary<int, NamedPlot> seen)
    {
        if (shares.Count == 0) return [];

        var inOrder = shares.OrderBy(share => share.PlotId).ToList();
        var amounts = Shares.Split(amount, [.. inOrder.Select(share => share.Parts)], currency);

        return [.. inOrder
            .Select((share, index) => (share.PlotId, share.Parts, Amount: amounts[index]))
            .Where(part => seen.ContainsKey(part.PlotId))
            .Select(part => new RecordPart(seen[part.PlotId], part.Parts, part.Amount))];
    }
}