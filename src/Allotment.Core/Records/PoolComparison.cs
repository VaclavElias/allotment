namespace Allotment.Core;

/// <summary>
/// A year of a pool, its plan beside its records, in one currency.
/// </summary>
/// <param name="Pool">The pool, with its plots in their order and what the user may do in it.</param>
/// <param name="Currency">The currency the amounts are in.</param>
/// <param name="Year">The year.</param>
/// <param name="Months">The twelve months of the year; none when a rate is missing.</param>
/// <param name="Now">The month it is now: a month after it has not begun.</param>
/// <param name="Recorded">
/// What the records say of the year, with the months of the pool's earliest and latest record of all and the
/// rates the amounts of accounts in another currency were converted with.
/// </param>
/// <param name="IncomeNames">The names of the pool's planned incomes, by the line's id, for the incomes the months name.</param>
/// <param name="MissingRate">The currency a sum needed a rate for and found none; null when the months are there.</param>
public sealed record PoolComparison(PoolSummary Pool, string Currency, int Year, IReadOnlyList<Monthly<ComparedSums>> Months, Month Now, PoolRecorded Recorded, IReadOnlyDictionary<int, string> IncomeNames, string? MissingRate = null)
{
    /// <summary>
    /// The amounts are not in the pool's own currency: they are to look at.
    /// </summary>
    public bool IsConverted => Currency != Pool.Currency;

    /// <summary>
    /// The months of the year that have begun, as one: a month ahead has no record to set its plan beside.
    /// </summary>
    public ComparedSums SoFar { get; } = ComparedSums.Of(Months.Where(month => month.Month <= Now).Select(month => month.Sums));

    /// <summary>
    /// Of the months that have begun, those the plan says something of, as one: what a total is marked by, so
    /// that the records of a month before the plan started are not held against it.
    /// </summary>
    public ComparedSums PlannedSoFar { get; } = ComparedSums.Of(Months.Where(month => month.Month <= Now && month.Sums.IsPlanned).Select(month => month.Sums));

    /// <summary>
    /// Of the months that are over, those the plan says something of, as one: what the total of what came
    /// in and of what was left is marked by, since less than planned is no shortfall in a month that is not
    /// over, and a year would otherwise say nothing of the kind until its end.
    /// </summary>
    public ComparedSums PlannedOver { get; } = ComparedSums.Of(Months.Where(month => month.Month < Now && month.Sums.IsPlanned).Select(month => month.Sums));

    /// <summary>
    /// What follows a total's planned amount where the plan starts within the year: the month it is of from,
    /// as in " from Mar".
    /// </summary>
    public string? TotalNote => Pool.StartsOn is var start && start.Year == Year && start.Number > 1 ? $" from {start.Abbreviation}" : null;

    /// <summary>
    /// The years that can be shown: from the first record, or from the plan's start where that is earlier, to
    /// this year. A year ahead has no record to set its plan beside.
    /// </summary>
    public PeriodRange Years => new(new Month(Math.Min(Now.Year, Math.Min(Recorded.First?.Year ?? Now.Year, Pool.StartsOn.Year)), 1), Now, Now);

    /// <summary>
    /// The plots in an order: as they were added, by name, or by an amount of the total, the largest first,
    /// and by name where two are level. Over the plan is what the total is marked by, the months the plan
    /// covers, and of the plots level there the one that took the most comes first.
    /// </summary>
    public IReadOnlyList<PlotSummary> PlotsIn(PlotOrder order)
    {
        var plots = Pool.Plots;
        var byName = StringComparer.CurrentCultureIgnoreCase;

        return order switch
        {
            PlotOrder.Name => plots.OrderBy(plot => plot.Name, byName).ToList(),
            PlotOrder.Total => plots.OrderByDescending(plot => SoFar.Of(plot.Id).Real).ThenBy(plot => plot.Name, byName).ToList(),
            PlotOrder.Plan => plots.OrderByDescending(plot => SoFar.Of(plot.Id).Planned ?? 0).ThenBy(plot => plot.Name, byName).ToList(),
            PlotOrder.OverPlan => plots
                .OrderByDescending(plot => Over(PlannedSoFar.Of(plot.Id)))
                .ThenByDescending(plot => SoFar.Of(plot.Id).Real)
                .ThenBy(plot => plot.Name, byName)
                .ToList(),
            _ => plots
        };
    }

    /// <summary>
    /// The rows under the plots: what went out of no plot of the pool and what nobody explained, each where
    /// the year has any.
    /// </summary>
    public IReadOnlyList<ComparedLine<ComparedSums>> OtherLines()
    {
        var lines = new List<ComparedLine<ComparedSums>>();

        if (Months.Any(month => month.Sums.Elsewhere != 0))
        {
            lines.Add(new ComparedLine<ComparedSums>("elsewhere", "Elsewhere", sums => new ComparedAmount(null, sums.Elsewhere)) { IsRealAlone = true, Title = "What went out of plots of other pools, and to a commitment that goes out of no plot" });
        }

        if (Months.Any(month => month.Sums.Unexplained != 0))
        {
            lines.Add(new ComparedLine<ComparedSums>("unexplained", "Not explained", sums => new ComparedAmount(null, sums.Unexplained)) { IsRealAlone = true, Title = "The money out that nobody explained yet", LeadsTo = PoolTab.Records });
        }

        return lines;
    }

    /// <summary>
    /// The rows at the foot: what went out, what came in and what that left, and what the transfers moved
    /// where the year has any. Under what came in stand the incomes it is made of, when they are asked for:
    /// each planned income the year's months say something of, by name, and what came in as none of them.
    /// Under the transfers stand what they brought in and what they took out, when those are asked for.
    /// </summary>
    public IReadOnlyList<ComparedLine<ComparedSums>> FootLines(bool showsIncomes, bool showsTransfers = false)
    {
        var incomes = Months
            .SelectMany(month => month.Sums.Incomes)
            .Select(income => income.Id)
            .Distinct()
            .Select(lineId => (LineId: lineId, Name: IncomeNames.GetValueOrDefault(lineId) ?? "An income"))
            .OrderBy(income => income.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(income => income.LineId)
            .ToList();

        var lines = new List<ComparedLine<ComparedSums>>
        {
            new("went-out", "Went out", sums => sums.WentOut) { IsStrong = true, Title = "The rows above, added up" },
            new("came-in", "Came in", sums => sums.CameIn) { IsIncome = true, HasParts = incomes.Count > 0 }
        };

        if (showsIncomes && incomes.Count > 0)
        {
            foreach (var (lineId, name) in incomes)
            {
                lines.Add(new ComparedLine<ComparedSums>($"income-{lineId}", name, sums => sums.OfIncome(lineId)) { IsIncome = true, IsPart = true, LeadsTo = PoolTab.Lines });
            }

            if (Months.Any(month => month.Sums.OtherIncome != 0))
            {
                lines.Add(new ComparedLine<ComparedSums>("other-income", "Other income", sums => new ComparedAmount(null, sums.OtherIncome)) { IsRealAlone = true, IsPart = true, Title = "What came in as no planned income" });
            }
        }

        lines.Add(new ComparedLine<ComparedSums>("left", "Left", sums => sums.Left) { IsIncome = true, IsStrong = true, Title = "What came in less what went out" });

        lines.AddRange(TransferLines(showsTransfers));

        return lines;
    }

    // The row of the transfers, where a month has any: what they brought in less what they took out, which
    // is nothing where both ends of each are among the records, and under it each way, when asked for.
    private IEnumerable<ComparedLine<ComparedSums>> TransferLines(bool showsParts)
    {
        if (!Months.Any(month => month.Sums.Moved != 0 || month.Sums.TransferredIn != 0 || month.Sums.TransferredOut != 0)) yield break;

        yield return new ComparedLine<ComparedSums>("moved", "Transfers", sums => new ComparedAmount(null, sums.Moved)) { IsRealAlone = true, IsSigned = true, HasParts = true, Title = "What the transfers brought in less what they took out: neither income nor spending" };

        if (showsParts)
        {
            yield return new ComparedLine<ComparedSums>("moved-in", "Brought in", sums => new ComparedAmount(null, sums.TransferredIn)) { IsRealAlone = true, IsSigned = true, IsPart = true, Title = "What transfers brought into the pool's accounts" };
            yield return new ComparedLine<ComparedSums>("moved-out", "Taken out", sums => new ComparedAmount(null, -sums.TransferredOut)) { IsRealAlone = true, IsSigned = true, IsPart = true, Title = "What transfers took out of the pool's accounts" };
        }
    }

    // What the records say beyond the plan, and below zero what they left of it.
    private static decimal Over(ComparedAmount amount) => amount.Real - (amount.Planned ?? 0);
}