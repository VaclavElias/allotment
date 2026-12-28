namespace Allotment.Web.Components.Shared;

/// <summary>
/// The plan of one plot set beside the records, a year at a time, on the plot's page. The sums are
/// <see cref="ComparisonQueries"/>'s, asked anew for every year and after every change of the records of the
/// plot's pool, the plan or a rate, here or in another window; the year is kept here, while the page is open.
/// Which rows there are and the years that can be shown are <see cref="PlotComparison"/>'s to say, and the
/// table is a <see cref="ComparedTable{TSums}"/>, as a pool's is (D60).
/// </summary>
public partial class PlotCompared(ComparisonQueries comparisonQueries, ChangeNotifier changes, Today today) : CancellableComponent
{
    private readonly LatestRequest _loads = new();
    private PlotComparison? _comparison;
    private int _loadedPlotId;
    private int _year;

    /// <summary>
    /// The plot.
    /// </summary>
    [Parameter, EditorRequired]
    public required PlotSummary Plot { get; set; }

    private Month Now => _comparison?.Now ?? today.Month;

    private bool IsThisYear => _year == Now.Year;

    // The years that can be shown run from the first record that touches the plot to this year.
    private PeriodRange Years => _comparison?.Years ?? new PeriodRange(Now, Now, Now);

    private Period Shown => Core.Period.OfYear(_year);

    // The year that is not over yet is a year to date.
    private string Label => IsThisYear ? $"{Shown.Name} so far" : Shown.Name;

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // Another plot starts in this year again.
    protected override async Task OnParametersSetAsync()
    {
        if (_loadedPlotId == Plot.Id) return;

        _loadedPlotId = Plot.Id;
        _year = Now.Year;

        await LoadAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // Sums that come back after another year or another plot was asked for are not the ones wanted any
    // more, and two notices of one change ask once (D58).
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var comparison = await comparisonQueries.GetPlotAsync(Plot.Id, _year, DisposalToken);

        if (_loads.IsLatest(request)) _comparison = comparison;
    }

    private bool CanStep(int by) => Years.CanStep(Shown, by);

    private Task StepAsync(int by) => CanStep(by) ? ShowYearAsync(_year + by) : Task.CompletedTask;

    private Task GoToNowAsync() => ShowYearAsync(Now.Year);

    private async Task ShowYearAsync(int year)
    {
        _year = year;

        await LoadAsync();
    }

    // A record of the plot's pool, a line, a plot, a pool or a rate changed: the event comes from that code,
    // so go back through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        var isOfThePlan = notice.IsAny(DataChange.Plan, DataChange.Plots, DataChange.Pools, DataChange.Rates);

        if (!isOfThePlan && !(notice.Is(DataChange.Records) && notice.MayConcern(Plot.PoolId))) return;

        InvokeFromOutside(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }
}