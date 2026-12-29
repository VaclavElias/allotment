namespace Allotment.Core;

/// <summary>
/// What the records of a pool's accounts say really came in and went out, in a month or in several, by what
/// each record was said to be and in one currency. Every amount but a plot's is above zero or zero.
/// </summary>
/// <param name="Incomes">What came in as a planned income, by line, in the order of the lines' ids.</param>
/// <param name="OtherIncome">What came in as income that no line expected.</param>
/// <param name="Plots">
/// What went out of each plot, by a commitment's shares or by a record's own, less what came back into it, in
/// the order of the plots' ids: below zero where more came back than went out.
/// </param>
/// <param name="NoPlot">What paid a commitment that goes out of no plot.</param>
/// <param name="UnexplainedIn">The money in that nobody explained.</param>
/// <param name="UnexplainedOut">The money out that nobody explained.</param>
/// <param name="TransferredIn">What transfers brought into the accounts.</param>
/// <param name="TransferredOut">What transfers took out of them.</param>
/// <param name="Records">How many records there are.</param>
/// <param name="Unexplained">How many of them nobody explained.</param>
public sealed record RecordedSums(IReadOnlyList<ById<decimal>> Incomes, decimal OtherIncome, IReadOnlyList<ById<decimal>> Plots, decimal NoPlot, decimal UnexplainedIn, decimal UnexplainedOut, decimal TransferredIn, decimal TransferredOut, int Records, int Unexplained)
{
    /// <summary>
    /// No records.
    /// </summary>
    public static RecordedSums None { get; } = new([], 0, [], 0, 0, 0, 0, 0, 0, 0);

    /// <summary>
    /// What the payments of each commitment that goes out of a plot came to, by line, in the order of the
    /// lines' ids: the same money as is in <see cref="Plots"/>, said by what it paid.
    /// </summary>
    public IReadOnlyList<ById<decimal>> Commitments { get; init; } = [];

    /// <summary>
    /// What came in: the incomes, what nobody explained and what a plot got back beyond what went out of it.
    /// A transfer is nobody's income.
    /// </summary>
    public decimal CameIn => Incomes.Sum(income => income.Amount) + OtherIncome + UnexplainedIn - Plots.Where(plot => plot.Amount < 0).Sum(plot => plot.Amount);

    /// <summary>
    /// What went out: out of the plots, to a commitment with no plot and what nobody explained. A transfer is
    /// nobody's spending.
    /// </summary>
    public decimal WentOut => Plots.Where(plot => plot.Amount > 0).Sum(plot => plot.Amount) + NoPlot + UnexplainedOut;

    /// <summary>
    /// What the transfers left in the accounts: above zero when they brought more in than they took out.
    /// Two ends of one transfer that are both among the records come to nothing.
    /// </summary>
    public decimal Moved => TransferredIn - TransferredOut;

    /// <summary>
    /// What the accounts hold more at the end than at the start, which is all the records added up.
    /// </summary>
    public decimal Change => CameIn - WentOut + Moved;

    /// <summary>
    /// Several sums as one, as the months of a year are: what a plot got back in one month is taken off what
    /// went out of it in another.
    /// </summary>
    public static RecordedSums Of(IEnumerable<RecordedSums> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);

        var all = parts.ToList();

        return new RecordedSums(
            Together(all.SelectMany(sums => sums.Incomes)),
            all.Sum(sums => sums.OtherIncome),
            Together(all.SelectMany(sums => sums.Plots)),
            all.Sum(sums => sums.NoPlot),
            all.Sum(sums => sums.UnexplainedIn),
            all.Sum(sums => sums.UnexplainedOut),
            all.Sum(sums => sums.TransferredIn),
            all.Sum(sums => sums.TransferredOut),
            all.Sum(sums => sums.Records),
            all.Sum(sums => sums.Unexplained))
        {
            Commitments = Together(all.SelectMany(sums => sums.Commitments))
        };
    }

    private static List<ById<decimal>> Together(IEnumerable<ById<decimal>> amounts) =>
        [.. amounts.Together(parts => parts.Sum()).OrderBy(amount => amount.Id)];
}