namespace Allotment.Core;

/// <summary>
/// What is wrong in a pool, for its map to say on the boxes: the plots that go below nothing in the months
/// ahead, each with the first month it does, and the commitments whose payments came to more than the plan
/// said in the month that ended last, each with that month. A box with nothing wrong is not in it.
/// </summary>
public sealed record MapConcerns(IReadOnlyDictionary<int, Month> ShortPlots, IReadOnlyDictionary<int, Month> OverLines)
{
    /// <summary>
    /// Nothing wrong, or nothing known.
    /// </summary>
    public static MapConcerns None { get; } = new(new Dictionary<int, Month>(), new Dictionary<int, Month>());

    /// <summary>
    /// What is wrong, read from the months ahead, and from the plan and the records of one month that is
    /// over. A commitment is over its plan only in a month the plan had it in: a payment that fell in a month
    /// beside its own is no overspending. With something missing, nothing is said of that part.
    /// </summary>
    public static MapConcerns Of(PoolProjection? ahead, PoolProjection? planned, PoolRecorded? recorded, Month over)
    {
        var shortPlots = new Dictionary<int, Month>();

        foreach (var month in ahead?.Months ?? [])
        {
            foreach (var plot in month.Sums.Plots.Where(plot => plot.Balance < 0))
            {
                shortPlots.TryAdd(plot.PlotId, month.Month);
            }
        }

        var overLines = new Dictionary<int, Month>();

        if (planned?.Months.FirstOrDefault(month => month.Month == over) is { } plan && recorded is { MissingRate: null })
        {
            var paid = recorded.Months.Where(month => month.Month == over).SelectMany(month => month.Sums.Commitments).ToDictionary(line => line.Id, line => line.Amount);

            foreach (var line in plan.Sums.Plots.SelectMany(plot => plot.Commitments).GroupBy(line => line.LineId))
            {
                if (paid.GetValueOrDefault(line.Key) > line.Sum(part => part.Amount))
                {
                    overLines[line.Key] = over;
                }
            }
        }

        return new MapConcerns(shortPlots, overLines);
    }
}