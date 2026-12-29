namespace Allotment.Core;

/// <summary>
/// What the Months tab says of a pool's months taken together (D60): the column of totals that ends its table,
/// the rows of what other pools were given, and the first month in which the plan allots more than there is.
/// The amounts are in the currency of the months, the pool's own or the one they were converted to.
/// </summary>
public sealed class PoolMonthsTotals(PoolProjection projection)
{
    private readonly PoolProjection _projection = projection ?? throw new ArgumentNullException(nameof(projection));

    /// <summary>
    /// True where there is no table worth drawing: a pool with no plot and nothing coming in.
    /// </summary>
    public bool IsEmpty => _projection.Pool.Plots.Count == 0 && Months.All(month => month.Sums.Income == 0);

    /// <summary>
    /// The other pools the allotments give to in these months, in the order the user's pools come in, and
    /// last, as null, the pools the user has no access to, which are one row with no name (D66). A pool is
    /// one of them where any month took something for it, also where the months cancel each other out.
    /// </summary>
    public IReadOnlyList<NamedPool?> PoolsGivenTo
    {
        get
        {
            var pools = _projection.OtherPools.Where(other => IsGivenTo(other.Id)).ToList<NamedPool?>();

            if (IsGivenTo(null))
            {
                pools.Add(null);
            }

            return pools;
        }
    }

    /// <summary>
    /// What came in over the months.
    /// </summary>
    public decimal Income => Months.Sum(month => month.Sums.Income);

    /// <summary>
    /// What the rules took over the months.
    /// </summary>
    public decimal Allotted => Months.Sum(month => month.Sums.Allotted);

    /// <summary>
    /// What the months left, or took where it is below zero: what came in less what the rules took.
    /// </summary>
    public decimal Change => Income - Allotted;

    /// <summary>
    /// What is not allotted at the end of the last month, which the totals end with; nothing with no month.
    /// </summary>
    public decimal LastRemainder => Months.Count == 0 ? 0 : Months[^1].Sums.Remainder;

    /// <summary>
    /// What the pool's plots hold together at the end of the last month; nothing with no month.
    /// </summary>
    public decimal LastInPlots => Months.Count == 0 ? 0 : InPlots(Months[^1].Sums);

    /// <summary>
    /// What the pool's plots hold together at the end of a month: the room there is beside what is not
    /// allotted, where one plot's shortfall stands against what another holds.
    /// </summary>
    public static decimal InPlots(ProjectedPool month)
    {
        ArgumentNullException.ThrowIfNull(month);

        return month.Plots.Sum(plot => plot.Balance);
    }

    /// <summary>
    /// The first month that ends with more allotted than there is, or null where none does.
    /// </summary>
    public Monthly<ProjectedPool>? FirstShortMonth => Months.FirstOrDefault(month => month.Sums.Remainder < 0);

    private IReadOnlyList<Monthly<ProjectedPool>> Months => _projection.Months;

    /// <summary>
    /// What a plot was allotted and what went out of it over the months, those before it starts left out.
    /// </summary>
    public (decimal CameIn, decimal WentOut) OfPlot(int plotId)
    {
        decimal cameIn = 0, wentOut = 0;

        foreach (var month in Months)
        {
            if (month.Sums.Of(plotId) is not { } sums) continue;

            cameIn += sums.Received;
            wentOut += sums.Spent;
        }

        return (cameIn, wentOut);
    }

    /// <summary>
    /// What the allotments took from this pool for another one over the months, in the currency of the
    /// months; with no pool named, for the pools the user has no access to.
    /// </summary>
    public decimal TakenFor(int? poolId) => Months.Sum(month => month.Sums.GivenTo(poolId).Taken);

    /// <summary>
    /// What another pool was given over the months, in its own currency, where that says more than what was
    /// taken for it: null for a pool in the currency of the months, for months that were converted, whose
    /// amounts are all in one currency, and for the pools the user has no access to, of which only what left
    /// this pool is said.
    /// </summary>
    public Money? GivenInItsOwn(NamedPool? other) => other is null || other.Currency == _projection.Currency || _projection.IsConverted
        ? null
        : new Money(Months.Sum(month => month.Sums.GivenTo(other.Id).Given), other.Currency);

    private bool IsGivenTo(int? poolId) => Months.Any(month => month.Sums.GivenTo(poolId).Taken != 0);
}