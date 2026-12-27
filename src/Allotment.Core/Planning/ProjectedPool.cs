namespace Allotment.Core;

/// <summary>
/// A pool in one month, in its own currency: what came in, what its rules took, and the remainder at the
/// month's end, which can be below zero when the plan allots more than comes in.
/// </summary>
public sealed record ProjectedPool(
    int PoolId,
    decimal Income,
    decimal Allotted,
    decimal Remainder,
    IReadOnlyList<ProjectedLine> Incomes,
    IReadOnlyList<ProjectedAllotment> Allotments,
    IReadOnlyList<ProjectedPlot> Plots)
{
    /// <summary>
    /// A plot's sums in this month; null when the plot has not started by then.
    /// </summary>
    public ProjectedPlot? Of(int plotId) => Plots.FirstOrDefault(plot => plot.PlotId == plotId);

    /// <summary>
    /// What the pool's allotments gave to the plots of another pool in this month: what they took from this
    /// pool, in the currency of the month's amounts, and what that pool was given, in its own. With no pool
    /// named it is what went to the pools the user has no access to, all of them together.
    /// </summary>
    public (decimal Taken, decimal Given) GivenTo(int? poolId)
    {
        var allotments = Allotments.Where(allotment => allotment.ToPoolId == poolId).ToList();

        return (allotments.Sum(allotment => allotment.Taken), allotments.Sum(allotment => allotment.Given));
    }

    /// <summary>
    /// The same month as somebody with access to these pools is handed it: every allotment with the end that
    /// user sees (<see cref="ProjectedAllotment.SeenWith"/>). The sums are the same for whoever looks.
    /// </summary>
    public ProjectedPool SeenWith(IReadOnlySet<int> poolIds)
    {
        ArgumentNullException.ThrowIfNull(poolIds);

        return this with
        {
            Allotments = [.. Allotments.Select(allotment => allotment.SeenWith(poolIds))],
            Plots = [.. Plots.Select(plot => plot.SeenWith(poolIds))]
        };
    }

    /// <summary>
    /// The same month in another currency, to look at and not to plan with: every amount is converted and
    /// rounded on its own, so a sum of them can differ from the converted sum by the currency's smallest
    /// unit. An allotment has one amount at both of its ends, that of the end that is in this pool.
    /// </summary>
    public ProjectedPool In(ExchangeRates rates, string from, string to)
    {
        ArgumentNullException.ThrowIfNull(rates);

        if (from == to) return this;

        decimal Converted(decimal amount) => rates.Convert(amount, from, to);

        ProjectedLine Line(ProjectedLine line) => line with { Amount = Converted(line.Amount) };

        return new ProjectedPool(
            PoolId,
            Converted(Income),
            Converted(Allotted),
            Converted(Remainder),
            [.. Incomes.Select(Line)],
            [.. Allotments.Select(allotment => allotment with { Taken = Converted(allotment.Taken), Given = Converted(allotment.Taken) })],
            [.. Plots.Select(plot => new ProjectedPlot(
                plot.PlotId,
                Converted(plot.Received),
                Converted(plot.Spent),
                Converted(plot.Balance),
                [.. plot.Allotments.Select(allotment => allotment with { Taken = Converted(allotment.Given), Given = Converted(allotment.Given) })],
                [.. plot.Commitments.Select(Line)]))]);
    }
}