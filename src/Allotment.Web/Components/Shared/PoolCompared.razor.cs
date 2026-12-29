namespace Allotment.Web.Components.Shared;

/// <summary>
/// The plan of a pool set beside the records of its accounts, a year at a time, on the pool's Months tab. The
/// sums are <see cref="ComparisonQueries"/>'s, asked anew for every year and after every change of the pool's
/// records, the plan or a rate, here or in another window; the year is kept by whoever shows the table, which
/// is told when another is asked for, and so is the order of the plots. Which rows there are, the order of
/// the plots and the years that can be shown are <see cref="PoolComparison"/>'s to say, and the table is a
/// <see cref="ComparedTable{TSums}"/>, as a plot's is (D60).
/// </summary>
public partial class PoolCompared(ComparisonQueries comparisonQueries, ChangeNotifier changes, Today today) : CancellableComponent
{
    // What the box that picks an order calls each.
    private static readonly (PlotOrder Order, string Name)[] _orders =
    [
        (PlotOrder.Added, "As added"),
        (PlotOrder.Name, "By name"),
        (PlotOrder.Total, "By total"),
        (PlotOrder.Plan, "By plan"),
        (PlotOrder.OverPlan, "By over the plan")
    ];

    private readonly LatestRequest _loads = new();

    // The cell that was pressed last: the guide under the table is about its month and its plot.
    private readonly GuidePick _pick = new();
    private bool _showsGuide = true;
    private bool _showsTransfers;
    private PoolComparison? _comparison;

    // The currency and the year the page asked for last, so that the table is placed once for each.
    private (string? Currency, Period? Period)? _placedBy;
    private int _year;

    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    /// <summary>
    /// The currency the page shows the table in; the pool's own when it says none.
    /// </summary>
    [Parameter]
    public string? Currency { get; set; }

    /// <summary>
    /// The year to show, or a month of it, as near as there is one to show; with none, this year.
    /// </summary>
    [Parameter]
    public Period? Period { get; set; }

    /// <summary>
    /// Another year is asked for: whoever shows the table hands it back as <see cref="Period"/>.
    /// </summary>
    [Parameter]
    public EventCallback<Period> OnPeriod { get; set; }

    /// <summary>
    /// Each income has a row of its own under what came in.
    /// </summary>
    [Parameter]
    public bool ShowsIncomes { get; set; }

    /// <summary>
    /// The rows of the incomes are asked for, with true, or asked away: whoever shows the table hands it back
    /// as <see cref="ShowsIncomes"/>.
    /// </summary>
    [Parameter]
    public EventCallback<bool> OnShowsIncomes { get; set; }

    /// <summary>
    /// The order the plots stand in; the one they were added in until another is picked.
    /// </summary>
    [Parameter]
    public PlotOrder Order { get; set; }

    /// <summary>
    /// Another order is asked for: whoever shows the table hands it back as <see cref="Order"/>.
    /// </summary>
    [Parameter]
    public EventCallback<PlotOrder> OnOrder { get; set; }

    /// <summary>
    /// What stands at the start of the bar above the table: the switch between the plan and the records.
    /// </summary>
    [Parameter]
    public RenderFragment? Lead { get; set; }

    private Month Now => _comparison?.Now ?? today.Month;

    private bool IsThisYear => _year == Now.Year;

    // The years that can be shown, which the sums say once they are read: until then, from the plan's start.
    private PeriodRange Years => _comparison?.Years ?? new PeriodRange(new Month(Math.Min(Now.Year, Pool.StartsOn.Year), 1), Now, Now);

    // The year that is not over yet is a year to date.
    private string Label => IsThisYear ? $"{Shown.Name} so far" : Shown.Name;

    private Period Shown => Core.Period.OfYear(_year);

    // The transfers' two rows are shown and hidden here alone: no address says them, as one does the incomes.
    private static bool IsTransfers(ComparedLine<ComparedSums> line) => line.Key == "moved";

    private bool ShowsPartsOf(ComparedLine<ComparedSums> line) => IsTransfers(line) ? _showsTransfers : ShowsIncomes;

    private string PartsTitle(ComparedLine<ComparedSums> line) => IsTransfers(line)
        ? _showsTransfers ? "Hide what the transfers brought in and took out" : "Show what the transfers brought in and took out"
        : ShowsIncomes ? "Hide the incomes" : "Show each income";

    // The guide's points, and after them what is to say of this year alone: where the plan starts within it
    // or after it, and where an account keeps another currency than the table's, the rate, and that it is today's.
    private IReadOnlyList<GuidePoint> PointsOf(ComparedGuide guide)
    {
        var points = guide.Points.ToList();

        if ((_comparison?.Pool ?? Pool).StartsOn is var start && start > new Month(_year, 1))
        {
            points.Add(new GuidePoint("start", "The plan's start", $"It starts in {start.Name}: the months before it have the records alone, and Total has the plan of the months from then and is marked by them."));
        }

        if (_comparison is { Recorded.ConvertedCurrencies.Count: > 0 } comparison)
        {
            points.Add(new GuidePoint("converted", "Another currency", $"The records of an account in {string.Join(" or ", comparison.Recorded.ConvertedCurrencies)} are converted at the rate in use today, not at the rate of their day: {RateText.Of(comparison.Recorded.Rates, comparison.Recorded.ConvertedCurrencies, comparison.Currency)}."));
        }

        return points;
    }

    protected override void OnInitialized() => changes.Changed += OnChanged;

    protected override async Task OnParametersSetAsync()
    {
        if (_placedBy == (Currency, Period)) return;

        _placedBy = (Currency, Period);
        _year = Math.Min(Period?.Year ?? Now.Year, Now.Year);

        await LoadAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // A plot's row: what the records say went out of it, with what its commitments said.
    private static ComparedLine<ComparedSums> LineOf(PlotSummary plot) => new($"plot-{plot.Id}", plot.Name, sums => sums.Of(plot.Id));

    // The tab of the pool's page a row's name leads to, where the line says one.
    private string? AddressOf(ComparedLine<ComparedSums> line) => line.LeadsTo is { } tab ? PoolAddress.Of(Pool.Id, tab) : null;

    // The Records tab with what a plot's total of the year adds up: the records of the year that are given to
    // the plot or pay a commitment out of it. The plot is named by its id, so they are the plot's own
    // whatever another plot is called (D59).
    private string RecordsOf(PlotSummary plot) => PoolAddress.OfRecords(Pool.Id, plot.Id, Shown);

    // The year asked for is read, which says from when there are records, and an earlier year than any
    // there is gives way to the first. The sums are taken in with the year they are of, and only where
    // nothing else was asked for meanwhile (D58): the year gives way to no answer that was dropped.
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var year = _year;
        var comparison = await comparisonQueries.GetPoolAsync(Pool.Id, year, Currency, DisposalToken);

        if (!_loads.IsLatest(request)) return;

        if (comparison?.Years.Within(Core.Period.OfYear(year)).Year is { } within && within != year)
        {
            year = within;
            comparison = await comparisonQueries.GetPoolAsync(Pool.Id, year, Currency, DisposalToken);

            if (!_loads.IsLatest(request)) return;
        }

        // Another year has other months: the guide starts again with its own.
        if (year != _comparison?.Year) _pick.ForgetMonth();

        _comparison = comparison;
        _year = year;
    }

    private bool CanStep(int by) => Years.CanStep(Shown, by);

    private async Task StepAsync(int by)
    {
        if (!CanStep(by)) return;

        await OnPeriod.InvokeAsync(Shown.Step(by));
    }

    private Task GoToNowAsync() => OnPeriod.InvokeAsync(Years.AtNow(isYear: true));

    private Task TogglePartsAsync(ComparedLine<ComparedSums> line)
    {
        if (!IsTransfers(line)) return OnShowsIncomes.InvokeAsync(!ShowsIncomes);

        _showsTransfers = !_showsTransfers;

        return Task.CompletedTask;
    }

    private Task SetOrderAsync(ChangeEventArgs change) =>
        OnOrder.InvokeAsync(Enum.TryParse<PlotOrder>(change.Value?.ToString(), out var order) ? order : PlotOrder.Added);

    // A record of the pool, a line, a plot, a pool or a rate changed: the event comes from that code, so go
    // back through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        var isOfThePlan = notice.IsAny(DataChange.Plan, DataChange.Plots, DataChange.Pools, DataChange.Rates);

        if (!isOfThePlan && !(notice.Is(DataChange.Records) && notice.MayConcern(Pool.Id))) return;

        InvokeFromOutside(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }
}