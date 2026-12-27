namespace Allotment.Core;

/// <summary>
/// Where a figure or a name leads: a tab of a pool's page, or a plot's page. A sum says where with this, and
/// the web project makes the link of it (D59): no address of a plot's page is written here.
/// </summary>
public sealed record Destination
{
    private Destination(PoolAddress? pool, int? plotId)
    {
        Pool = pool;
        PlotId = plotId;
    }

    /// <summary>
    /// The pool's page it leads to, with its tab; null where it leads to a plot's page.
    /// </summary>
    public PoolAddress? Pool { get; }

    /// <summary>
    /// The plot whose page it leads to; null where it leads to a pool's page.
    /// </summary>
    public int? PlotId { get; }

    public static Destination To(PoolAddress pool)
    {
        ArgumentNullException.ThrowIfNull(pool);

        return new Destination(pool, null);
    }

    public static Destination ToPool(int poolId, PoolTab tab = PoolTab.Months) => new(new PoolAddress(poolId, tab), null);

    public static Destination ToPlot(int plotId) => new(null, plotId);
}