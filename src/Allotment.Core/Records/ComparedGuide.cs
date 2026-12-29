namespace Allotment.Core;

/// <summary>
/// The guide under the table that sets a pool's plan beside its records (D60): a point for each kind of row
/// the year has, in the table's order, each with an example of one month and one plot and with what the Total
/// column says, and then what holds for the whole table. The examples are read from the same sums the table
/// shows: a sum is written out part by part only where the parts add up to the amount the table has.
/// </summary>
/// <param name="comparison">The year the table shows.</param>
/// <param name="month">The month the examples are of; with none, or one outside the year, the month it is now, and of a year that is over its last.</param>
/// <param name="plotId">The plot the examples are of; with none, or one the pool has not, the first the month says something of.</param>
public sealed class ComparedGuide(PoolComparison comparison, Month? month = null, int? plotId = null)
{
    private readonly PoolComparison _comparison = comparison ?? throw new ArgumentNullException(nameof(comparison));

    /// <summary>
    /// The month the examples are of; null where the year has no month, and no example.
    /// </summary>
    public Month? Month => Shown?.Month;

    /// <summary>
    /// The plot the examples are of; null for a pool with no plot.
    /// </summary>
    public PlotSummary? Plot
    {
        get
        {
            var plots = _comparison.Pool.Plots;

            return plots.FirstOrDefault(plot => plot.Id == plotId)
                ?? plots.FirstOrDefault(plot => Shown?.Sums.Of(plot.Id) is { IsNone: false })
                ?? plots.FirstOrDefault();
        }
    }

    /// <summary>
    /// The points, in the order of the table's rows; those of a row the year has not are left out.
    /// </summary>
    public IReadOnlyList<GuidePoint> Points
    {
        get
        {
            var points = new List<GuidePoint>();
            var others = _comparison.OtherLines().Select(line => line.Key).ToList();

            if (Plot is { } plot)
            {
                points.Add(OfPlot(plot));
            }

            if (others.Contains("elsewhere"))
            {
                points.Add(OfRealAlone("elsewhere", "Elsewhere", "What went out of plots of other pools, and to a commitment that goes out of no plot. The plan of this pool says nothing of it.", sums => sums.Elsewhere));
            }

            if (others.Contains("unexplained"))
            {
                points.Add(OfRealAlone("unexplained", "Not explained", "The money out that nobody explained yet. Its name leads to the records, where it is explained.", sums => sums.Unexplained));
            }

            points.AddRange([OfWentOut(), OfCameIn(), OfLeft()]);

            if (_comparison.FootLines(showsIncomes: false).Any(line => line.Key == "moved"))
            {
                points.Add(OfTransfers());
            }

            points.Add(new GuidePoint("ahead", "A month ahead", "It has the plan alone: there is no record yet to set beside it."));
            points.Add(new GuidePoint("total", "Total", "It adds up the months that have begun, and is marked by those of them the plan covers. What came in and what was left are red there where the months that are over brought less than they planned."));

            return points;
        }
    }

    /// <summary>
    /// The point that is of a row of the table, by the row's key: a row of what another is made of, as an
    /// income under what came in, has that row's point.
    /// </summary>
    public static string PointOf(string lineKey)
    {
        ArgumentNullException.ThrowIfNull(lineKey);

        return lineKey switch
        {
            "other-income" => "came-in",
            "moved-in" or "moved-out" => "moved",
            _ when lineKey.StartsWith("income-", StringComparison.Ordinal) => "came-in",
            _ => lineKey
        };
    }

    private Monthly<ComparedSums>? Shown
    {
        get
        {
            var months = _comparison.Months;

            return months.FirstOrDefault(shown => shown.Month == month)
                ?? months.FirstOrDefault(shown => shown.Month == _comparison.Now)
                ?? months.LastOrDefault();
        }
    }

    private bool IsAhead => Shown is { } shown && shown.Month > _comparison.Now;

    private GuidePoint OfPlot(PlotSummary plot) => new("plot", "A plot's row", "The upper amount is what the records say went out of the plot, less what came back into it, and the lower what its commitments of the month said. A plot that took more than its commitments is red, and \"not planned\" stands where money went out of a plot that had no commitment in the month.")
    {
        Example = Shown is null ? null : $"{plot.Name}: {Against(Shown.Sums.Of(plot.Id), "went out")}.",
        Total = $"{plot.Name}: {TotalAgainst(sums => sums.Of(plot.Id), "went out")}."
    };

    private GuidePoint OfRealAlone(string key, string name, string text, Func<ComparedSums, decimal> of) => new(key, name, text)
    {
        Example = Shown is null ? null : IsAhead ? "The month has not begun." : $"{Text(of(Shown.Sums))}.",
        Total = $"{Text(of(_comparison.SoFar))} over the months that have begun."
    };

    private GuidePoint OfWentOut() => new("went-out", "Went out", "The rows above, added up, with what the commitments of the pool's plots said under it.")
    {
        Example = Shown is null ? null : IsAhead ? $"{Against(Shown.Sums.WentOut, "went out")}." : $"{WentOutSum(Shown.Sums)}; {Planned(Shown.Sums.WentOut.Planned)}.",
        Total = $"{WentOutSum(_comparison.SoFar)}; {Planned(_comparison.SoFar.WentOut.Planned, isTotal: true)}."
    };

    // The plots, what went out elsewhere and what nobody explained, as the three add up to what went out.
    private string WentOutSum(ComparedSums sums)
    {
        var parts = new List<(string Name, decimal Amount)> { ("the plots", sums.Plots.Sum(plot => plot.Amount.Real)) };

        if (sums.Elsewhere != 0)
        {
            parts.Add(("elsewhere", sums.Elsewhere));
        }

        if (sums.Unexplained != 0)
        {
            parts.Add(("not explained", sums.Unexplained));
        }

        return parts.Sum(part => part.Amount) == sums.WentOut.Real
            ? GuideSums.Sum(parts, sums.WentOut.Real, _comparison.Currency)
            : $"{Text(sums.WentOut.Real)} went out";
    }

    private GuidePoint OfCameIn() => new("came-in", "Came in", "What the records say came in, with what the plan said under it. It is red where a month that is over brought less than planned. The arrow beside it shows each planned income of its own, with what its line said and what the records that are it add up to.")
    {
        Example = Shown is null ? null : $"{Against(Shown.Sums.CameIn, "came in")}.",
        Total = $"{TotalAgainst(sums => sums.CameIn, "came in")}."
    };

    private GuidePoint OfLeft() => new("left", "Left", "What came in less what went out, as the records say and, under it, as the plan said.")
    {
        Example = Shown is null ? null : IsAhead ? $"{Against(Shown.Sums.Left, "left")}." : $"{LeftSum(Shown.Sums)}; {Planned(Shown.Sums.Left.Planned)}.",
        Total = $"{LeftSum(_comparison.SoFar)}; {Planned(_comparison.SoFar.Left.Planned, isTotal: true)}."
    };

    private string LeftSum(ComparedSums sums) => $"{Text(sums.CameIn.Real)} came in - {Text(sums.WentOut.Real)} went out = {Text(sums.Left.Real)}";

    private GuidePoint OfTransfers() => new("moved", "Transfers", "What the transfers brought into the pool's accounts less what they took out: neither income nor spending, so it stands apart, and it is nothing where both ends of each transfer are among the records. The arrow beside it shows each way.")
    {
        Example = Shown is null ? null : IsAhead ? "The month has not begun." : $"{MovedSum(Shown.Sums)}.",
        Total = $"{MovedSum(_comparison.SoFar)}."
    };

    private string MovedSum(ComparedSums sums) => sums.TransferredIn - sums.TransferredOut == sums.Moved
        ? $"{Text(sums.TransferredIn)} brought in - {Text(sums.TransferredOut)} taken out = {Text(sums.Moved)}"
        : Text(sums.Moved);

    // What the records of a month say beside what the plan said, and how far apart the two are; of a month ahead, the plan alone.
    private string Against(ComparedAmount amount, string verb)
    {
        if (IsAhead) return amount.Planned is { } ahead ? $"the plan says {Text(ahead)}, and the month has not begun" : "the month has not begun";

        return amount.Planned is { } planned
            ? $"{Text(amount.Real)} {verb}, {Apart(amount.Real, planned)}"
            : $"{Text(amount.Real)} {verb}; {Planned(null)}";
    }

    // The same of the total, which the table marks by the months the plan covers: where the plan starts within
    // the year, the records of the months before it are not held against it, so those the plan covers are said apart.
    private string TotalAgainst(Func<ComparedSums, ComparedAmount> of, string verb)
    {
        var all = of(_comparison.SoFar);
        var covered = of(_comparison.PlannedSoFar);
        var real = $"{Text(all.Real)} {verb} over the months that have begun";

        if (covered.Planned is not { } planned) return $"{real}; {Planned(null, isTotal: true)}";

        return covered.Real == all.Real
            ? $"{real}, {Apart(all.Real, planned)}"
            : $"{real}; in those the plan covers{_comparison.TotalNote}, {Text(covered.Real)}, {Apart(covered.Real, planned)}";
    }

    private string Apart(decimal real, decimal planned) => real == planned
        ? "as planned"
        : $"{Text(Math.Abs(real - planned))} {(real > planned ? "more" : "less")} than the {Text(planned)} planned";

    private string Planned(decimal? planned, bool isTotal = false) => planned is { } amount
        ? $"the plan said {Text(amount)}{(isTotal ? $" for the months{_comparison.TotalNote ?? " that have begun"}" : null)}"
        : isTotal ? "the plan had not started in any of them" : "the plan had not started";

    private string Text(decimal amount) => GuideSums.Text(amount, _comparison.Currency);
}