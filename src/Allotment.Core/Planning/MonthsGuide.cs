namespace Allotment.Core;

/// <summary>
/// The guide under the table of a pool's months ahead (D60): a point for each kind of row, in the table's
/// order, each with an example of one month and one plot and with what the Total column says. The examples
/// are read from the same sums the table shows and are never worked out a second time: a sum is written out
/// part by part only where the parts add up to the amount the table has, and is the amount alone otherwise.
/// </summary>
/// <param name="projection">The months the table shows.</param>
/// <param name="totals">What the table's last column says of them.</param>
/// <param name="monthIndex">The month the examples are of, by its place; one outside the months is the nearest.</param>
/// <param name="plotId">The plot the examples are of; with none, or one the pool has not, the first that moves in the month.</param>
public sealed class MonthsGuide(PoolProjection projection, PoolMonthsTotals totals, int monthIndex = 0, int? plotId = null)
{
    private readonly PoolProjection _projection = projection ?? throw new ArgumentNullException(nameof(projection));
    private readonly PoolMonthsTotals _totals = totals ?? throw new ArgumentNullException(nameof(totals));
    private readonly int _index = Math.Clamp(monthIndex, 0, Math.Max(0, (projection ?? throw new ArgumentNullException(nameof(projection))).Months.Count - 1));

    /// <summary>
    /// The month the examples are of; null where there is no month, and no example.
    /// </summary>
    public Month? Month => Shown?.Month;

    /// <summary>
    /// The plot the examples are of; null for a pool with no plot.
    /// </summary>
    public PlotSummary? Plot
    {
        get
        {
            var plots = _projection.Pool.Plots;

            return plots.FirstOrDefault(plot => plot.Id == plotId)
                ?? plots.FirstOrDefault(plot => Shown?.Sums.Of(plot.Id) is { } sums && (sums.Received != 0 || sums.Spent != 0))
                ?? plots.FirstOrDefault();
        }
    }

    /// <summary>
    /// The points, in the order of the table's rows; those of a row the table has not are left out.
    /// </summary>
    public IReadOnlyList<GuidePoint> Points
    {
        get
        {
            var points = new List<GuidePoint>();

            if (Plot is { } plot)
            {
                points.Add(OfPlot(plot));
            }

            if (_totals.PoolsGivenTo is [var other, ..])
            {
                points.Add(OfGiven(other));
            }

            points.AddRange([OfIncome(), OfAllotted(), OfMonth(), OfNotAllotted(), OfInPlots()]);

            return points;
        }
    }

    private Monthly<ProjectedPool>? Shown => _projection.Months.Count == 0 ? null : _projection.Months[_index];

    private Monthly<ProjectedPool>? Before => _index == 0 || Shown is null ? null : _projection.Months[_index - 1];

    private string Span => _projection.Months.Count == 1 ? "the month shown" : $"the {_projection.Months.Count} months shown";

    private GuidePoint OfPlot(PlotSummary plot)
    {
        var (cameIn, wentOut) = _totals.OfPlot(plot.Id);

        return new GuidePoint("plot", "A plot's row", "The amount is what the plot holds at the end of the month, and the place is empty where it holds nothing. Under it stand what the plot was allotted in the month, with a plus, and what its commitments took, with a minus.")
        {
            Example = Shown is null ? null : PlotExample(plot),
            Total = $"{plot.Name} was allotted {Text(cameIn)} and its commitments took {Text(wentOut)} over {Span}."
        };
    }

    // What the plot held before, what the month gave it and took from it, and what it holds: written as a sum
    // where it is one, which it is not in the month the plot starts with something in it.
    private string PlotExample(PlotSummary plot)
    {
        if (Shown!.Sums.Of(plot.Id) is not { } sums) return $"{plot.Name} has not started yet.";

        var moved = $"{Text(sums.Received)} allotted, {Text(sums.Spent)} taken by its commitments";

        return Before?.Sums.Of(plot.Id) is { } before && before.Balance + sums.Received - sums.Spent == sums.Balance
            ? $"{plot.Name} held {Text(before.Balance)} at the end of {Before.Month.Abbreviation}; + {Text(sums.Received)} allotted - {Text(sums.Spent)} taken by its commitments = {Text(sums.Balance)} held."
            : $"{plot.Name}: {moved}, and {Text(sums.Balance)} held at the end.";
    }

    private GuidePoint OfGiven(NamedPool? other)
    {
        var name = other is null ? "another pool" : other.Name;
        var inItsOwn = _totals.GivenInItsOwn(other) is { } given ? $", which is {given} there" : null;

        return new GuidePoint("given", "A row that starts with \"Given to\"", "What the allotments give to plots of another pool. The money is held there, so the row says only what was given, and above its total what that is in the other pool's currency where the two differ.")
        {
            Example = Shown is null ? null : $"{Text(Shown.Sums.GivenTo(other?.Id).Taken)} given to {name}.",
            Total = $"{Text(_totals.TakenFor(other?.Id))} given to {name} over {Span}{inItsOwn}."
        };
    }

    private GuidePoint OfIncome() => new("comes-in", "Comes in", "What the pool's incomes bring in the month, as its lines say.")
    {
        Example = Shown is null ? null : $"{Text(Shown.Sums.Income)}, of {Count(Shown.Sums.Incomes.Count, "income")}.",
        Total = $"{Text(_totals.Income)} over {Span}."
    };

    private GuidePoint OfAllotted() => new("allotted", "Allotted above", "What the allotments take for the rows above: the pluses of those rows, added up.")
    {
        Example = Shown is null ? null : AllottedExample(Shown.Sums),
        Total = $"{Text(_totals.Allotted)} over {Span}."
    };

    private string AllottedExample(ProjectedPool sums)
    {
        var parts = sums.Plots.Where(plot => plot.Received != 0).Select(plot => (NameOf(plot.PlotId), plot.Received)).ToList();

        parts.AddRange(_totals.PoolsGivenTo
            .Select(other => (Name: other is null ? "another pool" : other.Name, sums.GivenTo(other?.Id).Taken))
            .Where(part => part.Taken != 0));

        return parts.Sum(part => part.Item2) == sums.Allotted
            ? $"{GuideSums.Sum(parts, sums.Allotted, _projection.Currency)}."
            : $"{Text(sums.Allotted)}.";
    }

    private GuidePoint OfMonth() => new("month", "Not allotted, month", "What comes in less what is allotted above: what the month adds to what is not allotted, or takes from it.")
    {
        Example = Shown is null ? null : $"{Text(Shown.Sums.Income)} - {Text(Shown.Sums.Allotted)} = {Text(Shown.Sums.Income - Shown.Sums.Allotted)}.",
        Total = $"{Text(_totals.Income)} - {Text(_totals.Allotted)} = {Text(_totals.Change)} over {Span}."
    };

    private GuidePoint OfNotAllotted() => new("not-allotted", "Not allotted, added up", "What is not allotted at the end of the month, with the months before it. It is red where the plan allots more than there is.")
    {
        Example = Shown is null ? null : NotAllottedExample(Shown.Sums),
        Total = _projection.Months.Count == 0 ? null : $"That of the last month, {_projection.Months[^1].Month.Name}: {Text(_totals.LastRemainder)}."
    };

    private string NotAllottedExample(ProjectedPool sums)
    {
        var change = sums.Income - sums.Allotted;

        return Before is { } before && before.Sums.Remainder + change == sums.Remainder
            ? $"{Text(before.Sums.Remainder)} at the end of {before.Month.Abbreviation} {(change < 0 ? "-" : "+")} {Text(Math.Abs(change))} of the month = {Text(sums.Remainder)}."
            : $"{Text(sums.Remainder)} at the end of the month.";
    }

    private GuidePoint OfInPlots() => new("in-plots", "In the plots", "What the plots above hold together at the end of the month: their amounts added up, where one plot's shortfall stands against what another holds.")
    {
        Example = Shown is null ? null : InPlotsExample(Shown.Sums),
        Total = _projection.Months.Count == 0 ? null : $"That of the last month, {_projection.Months[^1].Month.Name}: {Text(_totals.LastInPlots)}."
    };

    private string InPlotsExample(ProjectedPool sums)
    {
        var parts = sums.Plots.Where(plot => plot.Balance != 0).Select(plot => (NameOf(plot.PlotId), plot.Balance)).ToList();

        return parts.Count == 0
            ? "No plot holds anything."
            : $"{GuideSums.Sum(parts, PoolMonthsTotals.InPlots(sums), _projection.Currency)}.";
    }

    private string NameOf(int id) => _projection.Pool.Plots.FirstOrDefault(plot => plot.Id == id)?.Name ?? "A plot";

    private string Text(decimal amount) => GuideSums.Text(amount, _projection.Currency);

    private static string Count(int count, string what) => count == 1 ? $"1 {what}" : $"{count} {what}s";
}