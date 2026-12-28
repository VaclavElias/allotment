using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// One plot: its name and colour, its balance in the months ahead, what it starts with, what it saves towards,
/// what comes into it and what goes out of it, under its pool's tabs and the pool's plots as tabs. The page
/// changes the plot through the service and follows what changes there, here or in another window. What it
/// reads comes in one load, taken in together and only where no later load was asked for (D58).
/// </summary>
public partial class PlotDetails(PlotService plotService, PoolService poolService, PlannedLineService lineService, AllotmentRuleService ruleService, ProjectionQueries projectionQueries, ChangeNotifier changes, NavigationManager navigation) : CancellableComponent
{
    private readonly LatestRequest _loads = new();
    private PlotSummary? _plot;

    // The plot the address asked for last, which the plot that is shown follows once it is read.
    private int? _askedPlotId;

    // The pool's Records tab with this plot's records, of every month: the plot is named by its id (D59).
    private string? RecordsAddress => _plot is null ? null : PoolAddress.OfRecords(_plot.PoolId, _plot.Id);

    // The plot's pool with its plots, for the tabs that lead to them.
    private PoolSummary? _pool;
    private PlotProjection? _projection;
    private List<LineSummary> _lines = [];
    private List<RuleSummary> _rules = [];
    private DeletionCounts _counts;

    // The plot that was asked for and is not there: the page says so only while the address is still of it.
    private int? _missingPlotId;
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

    // The plot is gone after this, and the page leaves for its pool. Where it was gone already, by a change
    // this window did not hear of, no notice comes, and the page reads again to find that out.
    private async Task DeleteAsync()
    {
        if (_plot is not { } plot) return;

        if (ChangeText.IsBehind(await plotService.DeleteAsync(plot.Id)))
        {
            await LoadAsync();
        }
    }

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

        InvokeFromOutside(async () =>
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

        // A year of the plot's months, or as far as its target where that is later.
        var projection = await projectionQueries.GetPlotToTargetAsync(plotId, DisposalToken);

        if (!_loads.IsLatest(request)) return;

        // A plot that was here and is gone was deleted, alone or with its pool: the page leaves for the pool,
        // which sends on to the overview when it is gone too.
        if (plot is null && shown?.Id == plotId)
        {
            navigation.NavigateTo(PoolAddress.Of(shown.PoolId));
            return;
        }

        if (shown?.Id != plotId)
        {
            _isChangingOpening = false;
            _isChangingTarget = false;
        }

        _plot = plot;
        _missingPlotId = plot is null ? plotId : null;
        _pool = pool;
        _rules = rules;
        _lines = lines;
        _counts = counts;
        _projection = projection;
    }
}