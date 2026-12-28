namespace Allotment.Core;

/// <summary>
/// What the Flow and the Months tabs of a pool's page showed last: the plan or the records, and of which
/// month or year. A link to either tab from another leads back to that, for as long as the page shows the
/// pool. The order of the plots where the plan is set beside the records, and whether each income has a row
/// of its own there, are kept from pool to pool: neither is a pool's own. It is replaced and never changed.
/// </summary>
public sealed record PoolTabsShown
{
    /// <summary>
    /// True where the Flow tab drew the records in the place of the plan.
    /// </summary>
    public bool FlowIsReal { get; init; }

    /// <summary>
    /// The month or the year the Flow tab drew; null where it started where it saw fit.
    /// </summary>
    public Period? FlowOf { get; init; }

    /// <summary>
    /// True where the Months tab set the plan beside the records.
    /// </summary>
    public bool MonthsIsReal { get; init; }

    /// <summary>
    /// The year the plan was set beside the records of; null where it started where it saw fit.
    /// </summary>
    public Period? MonthsOf { get; init; }

    /// <summary>
    /// The order the plots stand in where the plan is set beside the records.
    /// </summary>
    public PlotOrder Order { get; init; }

    /// <summary>
    /// True where each income has a row of its own there, under what came in. It is not in the address.
    /// </summary>
    public bool ShowsIncomes { get; init; }

    /// <summary>
    /// What stays when the page shows another pool: the order and the rows of the incomes.
    /// </summary>
    public PoolTabsShown InAnotherPool() => new() { Order = Order, ShowsIncomes = ShowsIncomes };

    /// <summary>
    /// What the tabs show once the page follows an address: the tab the address is of shows what it asks for.
    /// </summary>
    public PoolTabsShown Following(PoolAddress asked)
    {
        ArgumentNullException.ThrowIfNull(asked);

        // Only the plan beside the records has an order, so the plan alone says nothing of it.
        return asked.Tab switch
        {
            PoolTab.Flow => this with { FlowIsReal = asked.IsReal, FlowOf = asked.Period },
            PoolTab.Months => this with { MonthsIsReal = asked.IsReal, MonthsOf = asked.Period, Order = asked.IsReal ? asked.Order : Order },
            _ => this
        };
    }

    /// <summary>
    /// The address of a tab with what it showed last. An address says only what its tab reads, so one of
    /// another tab than the two says the tab alone.
    /// </summary>
    public PoolAddress AddressOf(int poolId, PoolTab tab) => tab == PoolTab.Months
        ? new(poolId, tab) { IsReal = MonthsIsReal, Period = MonthsOf, Order = Order }
        : new(poolId, tab) { IsReal = FlowIsReal, Period = FlowOf, Order = Order };
}