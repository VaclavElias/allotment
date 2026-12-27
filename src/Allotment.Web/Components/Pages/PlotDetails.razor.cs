using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// One plot: its name and colour, its balance in the months ahead, what it starts with, what it saves towards,
/// what comes into it and what goes out of it, under its pool's tabs and the pool's plots as tabs. The page
/// changes the plot through the service and follows what changes there, here or in another window. What it
/// reads comes in one load, taken in together and only where no later load was asked for (D58).
/// </summary>
public partial class PlotDetails(PlotService plotService, PoolService poolService, PlannedLineService lineService, AllotmentRuleService ruleService, ProjectionQueries projectionQueries, ChangeNotifier changes, NavigationManager navigation, Today today) : CancellableComponent
{
    private readonly LatestRequest _loads = new();
    private PlotSummary? _plot;

    // The plot the address asked for last, which the plot that is shown follows once it is read.
    private int? _askedPlotId;

    // The pool's Records tab with the search for this plot's records, of every month.
    private string? RecordsAddress => _plot is null ? null :
        $"{PoolTabs.AddressOf(_plot.PoolId, PoolTabs.Records)}&find={Uri.EscapeDataString(RecordSearch.PlotTerm(_plot.Name))}";

    // The plot's pool with its plots, for the tabs that lead to them.
    private PoolSummary? _pool;
    private PlotProjection? _projection;
    private List<LineSummary> _lines = [];
    private List<RuleSummary> _rules = [];
    private DeletionCounts _counts;
    private bool _isMissing;
    private bool _isChangingOpening;
    private bool _isChangingTarget;

    [Parameter]
    public int PlotId { get; set; }

    // The first of the plot's months ahead, which says what each rule gives; null when it is not known.
    private Monthly<ProjectedPlot>? MonthInHand => _projection?.Months.FirstOrDefault();

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // The page instance is reused when the address changes from one plot to another.
    protected override async Task OnParametersSetAsync()
    {
        if (_askedPlotId == PlotId) return;

        _askedPlotId = PlotId;
        await LoadAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // What a rule gives the plot in the month in hand, and what its pool takes for it.
    private MovedAmounts? MovedBy(RuleSummary rule) => MonthInHand is { } month ? MovedAmounts.Of(rule, month.Sums.Allotments) : null;

    // The header and the boxes act on the plot that is shown, which the address is ahead of while another
    // plot is read (D58). A change the user made takes no token: it is stored whatever page is shown by then.
    private Task RenameAsync(string name) => _plot is { } plot ? plotService.RenameAsync(plot.Id, name) : Task.CompletedTask;

    private Task SetColourAsync(Colour? colour) => _plot is { } plot ? plotService.SetColourAsync(plot.Id, colour) : Task.CompletedTask;

    // The plot is gone after this, and the page leaves for its pool.
    private Task DeleteAsync() => _plot is { } plot ? plotService.DeleteAsync(plot.Id) : Task.CompletedTask;

    private async Task SetOpeningAsync((Month Month, decimal Amount) opening)
    {
        if (_plot is not { } plot) return;

        await plotService.SetOpeningAsync(plot.Id, opening.Month, opening.Amount);
        _isChangingOpening = false;
    }

    private async Task SetTargetAsync((Month Month, decimal Amount) target)
    {
        if (_plot is not { } plot) return;

        await plotService.SetTargetAsync(plot.Id, target.Amount, target.Month);
        _isChangingTarget = false;
    }

    private Task RemoveTargetAsync() => _plot is { } plot ? plotService.SetTargetAsync(plot.Id, null, null) : Task.CompletedTask;

    // The plot, its pool, the plan or a rate changed, here, in the sidebar or in another window: the event
    // comes from that code, so go back through the renderer. The months follow any change of the plan and
    // of the rates, whatever the pool (D54).
    private void OnChanged(ChangeNotice notice)
    {
        if (!notice.IsAny(DataChange.Pools, DataChange.Plots, DataChange.Plan, DataChange.Rates)) return;

        _ = InvokeAsync(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }

    // Reads the plot, its pool with its plots, what comes into the plot and what goes out of it, what would
    // go with it, and its months ahead: into locals, and taken in together only where no later load was
    // asked for (D58). Two notices of one change are one load.
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var plotId = PlotId;
        var shown = _plot;
        var plot = await plotService.GetAsync(plotId, DisposalToken);
        var pool = plot is null ? null : await poolService.GetAsync(plot.PoolId, DisposalToken);
        var rules = await ruleService.GetPlotRulesAsync(plotId, DisposalToken);
        var lines = await lineService.GetPlotLinesAsync(plotId, DisposalToken);
        var counts = await plotService.GetDeletionCountsAsync(plotId, DisposalToken) ?? default;

        // The month is asked for once: the months start in the one their number was counted from.
        var now = today.Month;
        var projection = await projectionQueries.GetPlotAsync(plotId, MonthsToShow(plot, now), now, DisposalToken);

        if (!_loads.IsLatest(request)) return;

        // A plot that was here and is gone was deleted, alone or with its pool: the page leaves for the pool,
        // which sends on to the overview when it is gone too.
        if (plot is null && shown?.Id == plotId)
        {
            navigation.NavigateTo($"pools/{shown.PoolId}");
            return;
        }

        if (shown?.Id != plotId)
        {
            _isChangingOpening = false;
            _isChangingTarget = false;
        }

        _plot = plot;
        _isMissing = plot is null;
        _pool = pool;
        _rules = rules;
        _lines = lines;
        _counts = counts;
        _projection = projection;
    }

    // A year, or as far as the month the plot's target is to be reached in when that is later.
    private static int MonthsToShow(PlotSummary? plot, Month now)
    {
        var toTheTarget = plot?.TargetMonth is { } targetMonth ? now.MonthsUntil(targetMonth) + 1 : 0;

        return Math.Clamp(toTheTarget, ProjectionQueries.DefaultMonths, ProjectionQueries.MaxMonths);
    }
}