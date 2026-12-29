using System.Globalization;

namespace Allotment.Core;

/// <summary>
/// The address of a pool's page, as in "pools/4?tab=flow&amp;view=real&amp;of=2027-03": the tab, and what the tab
/// shows. It is the one place that reads such an address and that writes one (D59), so every link to a pool's
/// page asks it. An address says only what its tab reads: the plan or the records on the Flow and the Months
/// tabs, a month or a year where one of them has its own, the order of the plots where the plan is set beside
/// the records, and on the Records tab a search and the plot or the planned line whose records are asked for. The currency the
/// page is shown in goes with every tab, so it is still there on the way back to the months.
/// </summary>
public sealed record PoolAddress
{
    private const string RealView = "real";

    // What an address calls each order of the plots; the one they were added in is called by nothing.
    private static readonly (PlotOrder Order, string Key)[] _orders =
    [
        (PlotOrder.Name, "name"),
        (PlotOrder.Total, "total"),
        (PlotOrder.Plan, "plan"),
        (PlotOrder.OverPlan, "over")
    ];

    public PoolAddress(int poolId, PoolTab tab = PoolTab.Months)
    {
        PoolId = poolId;
        Tab = tab;
    }

    public int PoolId { get; }

    public PoolTab Tab { get; }

    /// <summary>
    /// The Flow tab draws the records in the place of the plan, or the Months tab sets the plan beside them:
    /// "view=real". No other tab has it.
    /// </summary>
    public bool IsReal { get; init; }

    /// <summary>
    /// The month or the year the Flow tab draws, or the year the plan is set beside the records of: "of=2027-03"
    /// or "of=2027". The plan's months start from this month, whatever is asked for.
    /// </summary>
    public Period? Period { get; init; }

    /// <summary>
    /// The order of the plots where the Months tab sets the plan beside the records: "sort=name".
    /// </summary>
    public PlotOrder Order { get; init; }

    /// <summary>
    /// The currency the page is shown in where that is not the pool's own: "in=GBP". The page follows it only
    /// where it is the currency of the overview's totals.
    /// </summary>
    public string? In { get; init; }

    /// <summary>
    /// The search the Records tab starts with, as it would be typed: "find=date:2027". A plot or an account
    /// it names is found by its name.
    /// </summary>
    public string? Find { get; init; }

    /// <summary>
    /// The plot whose records the Records tab starts with, by its id: "plot=12". A link from a figure names
    /// its plot so, and the records are those the figure counted, whatever other plot has a like name.
    /// </summary>
    public int? PlotId { get; init; }

    /// <summary>
    /// The planned line whose records the Records tab starts with, by its id: "line=30". The records are those
    /// that pay the line or are the income it is, of every month.
    /// </summary>
    public int? LineId { get; init; }

    private bool ShowsReal => IsReal && Tab is PoolTab.Flow or PoolTab.Months;

    /// <summary>
    /// The address of a tab of a pool's page, with nothing else in it.
    /// </summary>
    public static string Of(int poolId, PoolTab tab = PoolTab.Months) => new PoolAddress(poolId, tab).ToString();

    /// <summary>
    /// The address of the records that are given to a plot or pay a commitment out of it, those of a month or
    /// of a year where one is said: what a figure of the plot adds up.
    /// </summary>
    public static string OfRecords(int poolId, int plotId, Period? period = null) =>
        new PoolAddress(poolId, PoolTab.Records) { PlotId = plotId, Find = period is { } of ? RecordSearch.DateTerm(of) : null }.ToString();

    /// <summary>
    /// The address of the records that pay a planned line, or are the income it is.
    /// </summary>
    public static string OfLineRecords(int poolId, int lineId) => new PoolAddress(poolId, PoolTab.Records) { LineId = lineId }.ToString();

    /// <summary>
    /// What an address calls a tab: its name in small letters.
    /// </summary>
    public static string KeyOf(PoolTab tab) => tab.ToString().ToLowerInvariant();

    /// <summary>
    /// The tab an address asks for; the months when it asks for none, or for one there is not.
    /// </summary>
    public static PoolTab TabOf(string? key)
    {
        foreach (var tab in Enum.GetValues<PoolTab>())
        {
            if (string.Equals(KeyOf(tab), key, StringComparison.OrdinalIgnoreCase)) return tab;
        }

        return PoolTab.Months;
    }

    /// <summary>
    /// What an address calls an order of the plots; null for the one they were added in.
    /// </summary>
    public static string? KeyOf(PlotOrder order) => Array.Find(_orders, known => known.Order == order).Key;

    /// <summary>
    /// The order an address asks for; the one the plots were added in when it asks for none, or for one
    /// there is not.
    /// </summary>
    public static PlotOrder OrderOf(string? key) => Array.Find(_orders, known => string.Equals(known.Key, key, StringComparison.OrdinalIgnoreCase)).Order;

    /// <summary>
    /// The address the parts of one say, each as the address has it or null where it has none. What the tab
    /// does not read is left out, and so is what cannot be read: a month there is not, an id that is no number.
    /// </summary>
    public static PoolAddress Read(int poolId, string? tab = null, string? view = null, string? of = null, string? sort = null, string? shownIn = null, string? find = null, string? plot = null, string? line = null)
    {
        var shown = TabOf(tab);
        var isReal = shown is PoolTab.Flow or PoolTab.Months && string.Equals(view, RealView, StringComparison.OrdinalIgnoreCase);
        var isOfRecords = shown == PoolTab.Records;

        return new PoolAddress(poolId, shown)
        {
            IsReal = isReal,
            Period = shown == PoolTab.Flow || isReal ? Core.Period.Parse(of) : null,
            Order = shown == PoolTab.Months && isReal ? OrderOf(sort) : PlotOrder.Added,
            In = string.IsNullOrWhiteSpace(shownIn) ? null : shownIn.Trim(),
            Find = isOfRecords && !string.IsNullOrWhiteSpace(find) ? find : null,
            PlotId = isOfRecords && int.TryParse(plot, NumberStyles.None, CultureInfo.InvariantCulture, out var plotId) && plotId > 0 ? plotId : null,
            LineId = isOfRecords && int.TryParse(line, NumberStyles.None, CultureInfo.InvariantCulture, out var lineId) && lineId > 0 ? lineId : null
        };
    }

    /// <summary>
    /// The address a text is, counted from the site's root as in "pools/4?tab=lines"; null for the address of
    /// anything but a pool's page.
    /// </summary>
    public static PoolAddress? Parse(string? address)
    {
        if (address is null) return null;

        var parts = address.Split('#')[0].Split('?', 2);

        if (parts[0].Trim('/').Split('/') is not ["pools", var id] || !int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var poolId)) return null;

        var query = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var pair in parts.Length < 2 ? [] : parts[1].Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var named = pair.Split('=', 2);

            // The first of a name counts, and a plus is a space, as a browser writes one in a query.
            query.TryAdd(Unescaped(named[0]), named.Length < 2 ? "" : Unescaped(named[1]));
        }

        return Read(poolId, query.GetValueOrDefault("tab"), query.GetValueOrDefault("view"), query.GetValueOrDefault("of"), query.GetValueOrDefault("sort"), query.GetValueOrDefault("in"), query.GetValueOrDefault("find"), query.GetValueOrDefault("plot"), query.GetValueOrDefault("line"));
    }

    /// <summary>
    /// The same tab of another pool's page, with the plan or the records, the month or the year and the order
    /// that are shown. The currency, a search and a plot are the pool's own, and are not taken along.
    /// </summary>
    public PoolAddress InPool(int poolId) => new(poolId, Tab) { IsReal = IsReal, Period = Period, Order = Order };

    /// <summary>
    /// The address, counted from the site's root: the tab unless it is the months, and of the rest what the
    /// tab reads.
    /// </summary>
    public override string ToString()
    {
        var query = new List<string>(7);

        if (Tab != PoolTab.Months)
        {
            query.Add($"tab={KeyOf(Tab)}");
        }

        if (ShowsReal)
        {
            query.Add($"view={RealView}");
        }

        if ((Tab == PoolTab.Flow || ShowsReal) && Period is { } period)
        {
            query.Add($"of={period}");
        }

        if (Tab == PoolTab.Months && ShowsReal && KeyOf(Order) is { } order)
        {
            query.Add($"sort={order}");
        }

        if (Tab == PoolTab.Records && PlotId is { } plotId)
        {
            query.Add($"plot={plotId.ToString(CultureInfo.InvariantCulture)}");
        }

        if (Tab == PoolTab.Records && LineId is { } lineId)
        {
            query.Add($"line={lineId.ToString(CultureInfo.InvariantCulture)}");
        }

        if (Tab == PoolTab.Records && !string.IsNullOrWhiteSpace(Find))
        {
            query.Add($"find={Uri.EscapeDataString(Find)}");
        }

        if (!string.IsNullOrWhiteSpace(In))
        {
            query.Add($"in={Uri.EscapeDataString(In)}");
        }

        var page = $"pools/{PoolId.ToString(CultureInfo.InvariantCulture)}";

        return query.Count == 0 ? page : $"{page}?{string.Join('&', query)}";
    }

    private static string Unescaped(string text) => Uri.UnescapeDataString(text.Replace('+', ' '));
}