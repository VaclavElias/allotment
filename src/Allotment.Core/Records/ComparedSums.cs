namespace Allotment.Core;

/// <summary>
/// The plan of a pool set beside its records, of a month or of several, in one currency. What went out is the
/// plots, what went out elsewhere and what nobody explained added up, so a table of them adds up; a transfer
/// is neither income nor spending and stands apart.
/// </summary>
/// <param name="CameIn">What the plan said would come in, and what came in: the incomes and the money in that nobody explained.</param>
/// <param name="Incomes">The planned incomes that the plan or the records say something of, each of its own, by the line's id.</param>
/// <param name="OtherIncome">What came in as no planned income: with the incomes it adds up to what came in.</param>
/// <param name="Plots">The pool's plots, in the order they were given in.</param>
/// <param name="Elsewhere">What the records say went out of plots of other pools and to a commitment that goes out of no plot.</param>
/// <param name="Unexplained">The money out that nobody explained.</param>
/// <param name="WentOut">What the commitments of the pool's plots said, and all that went out.</param>
/// <param name="Moved">What the transfers left in the accounts: above zero when they brought more in than they took out.</param>
public sealed record ComparedSums(ComparedAmount CameIn, IReadOnlyList<ById<ComparedAmount>> Incomes, decimal OtherIncome, IReadOnlyList<ById<ComparedAmount>> Plots, decimal Elsewhere, decimal Unexplained, ComparedAmount WentOut, decimal Moved)
{
    /// <summary>
    /// Nothing planned and no records.
    /// </summary>
    public static ComparedSums None { get; } = new(default, [], 0, [], 0, 0, default, 0);

    /// <summary>
    /// What the transfers brought into the accounts: with what they took out it is <see cref="Moved"/>.
    /// </summary>
    public decimal TransferredIn { get; init; }

    /// <summary>
    /// What the transfers took out of the accounts.
    /// </summary>
    public decimal TransferredOut { get; init; }

    /// <summary>
    /// The plan says something of these months: it had started by then.
    /// </summary>
    public bool IsPlanned => CameIn.Planned is not null;

    /// <summary>
    /// What came in less what went out, as the plan said and as the records say.
    /// </summary>
    public ComparedAmount Left => new(CameIn.Planned - WentOut.Planned, CameIn.Real - WentOut.Real);

    /// <summary>
    /// A plot's amounts; nothing planned and nothing recorded for a plot that is not among them.
    /// </summary>
    public ComparedAmount Of(int plotId) => Plots.Of(plotId);

    /// <summary>
    /// A planned income's amounts; nothing planned and nothing recorded for a line that is not among them.
    /// </summary>
    public ComparedAmount OfIncome(int lineId) => Incomes.Of(lineId);

    /// <summary>
    /// Several sums as one, as the months of a year are.
    /// </summary>
    public static ComparedSums Of(IEnumerable<ComparedSums> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);

        var all = parts.ToList();

        return new ComparedSums(
            ComparedAmount.Of(all.Select(sums => sums.CameIn)),
            all.SelectMany(sums => sums.Incomes).Together(ComparedAmount.Of),
            all.Sum(sums => sums.OtherIncome),
            all.SelectMany(sums => sums.Plots).Together(ComparedAmount.Of),
            all.Sum(sums => sums.Elsewhere),
            all.Sum(sums => sums.Unexplained),
            ComparedAmount.Of(all.Select(sums => sums.WentOut)),
            all.Sum(sums => sums.Moved))
        {
            TransferredIn = all.Sum(sums => sums.TransferredIn),
            TransferredOut = all.Sum(sums => sums.TransferredOut)
        };
    }
}