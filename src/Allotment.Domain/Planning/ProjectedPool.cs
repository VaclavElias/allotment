namespace Allotment.Domain.Planning;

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