using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// One plot: its name and colour, its balance in the months ahead, what it starts with, what it saves towards,
/// what comes into it and what goes out of it, under its pool's tabs and the pool's plots as tabs. The page
/// changes the plot through the service and follows what changes there.
/// </summary>
public partial class PlotDetails(PlotService plotService, PoolService poolService, PlannedLineService lineService, AllotmentRuleService ruleService, ProjectionQueries projectionQueries, ChangeNotifier changes, NavigationManager navigation, Today today) : CancellableComponent
{
    private PlotSummary? _plot;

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
        if (_plot?.Id == PlotId) return;

        _isChangingOpening = false;
        _isChangingTarget = false;

        _plot = await plotService.GetAsync(PlotId, DisposalToken);
        _isMissing = _plot is null;

        await LoadLinksAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // What a rule gives the plot in the month in hand, and what its pool takes for it.
    private MovedAmounts? MovedBy(RuleSummary rule) => MonthInHand is { } month ? MovedAmounts.Of(rule, month.Sums.Allotments) : null;

    private Task RenameAsync(string name) => plotService.RenameAsync(PlotId, name, DisposalToken);

    private Task SetColourAsync(Colour? colour) => plotService.SetColourAsync(PlotId, colour, DisposalToken);

    // The plot is gone after this, and the page leaves for its pool.
    private Task DeleteAsync() => plotService.DeleteAsync(PlotId, DisposalToken);

    private async Task SetOpeningAsync((Month Month, decimal Amount) opening)
    {
        await plotService.SetOpeningAsync(PlotId, opening.Month, opening.Amount, DisposalToken);
        _isChangingOpening = false;
    }

    private async Task SetTargetAsync((Month Month, decimal Amount) target)
    {
        await plotService.SetTargetAsync(PlotId, target.Amount, target.Month, DisposalToken);
        _isChangingTarget = false;
    }

    private Task RemoveTargetAsync() => plotService.SetTargetAsync(PlotId, null, null, DisposalToken);

    // The plot or its pool changed, here or in the sidebar: the event comes from that code, so go back
    // through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        if (notice.IsAny(DataChange.Pools, DataChange.Plots, DataChange.Plan)) _ = InvokeAsync(FollowAsync);
    }

    // A plot that was here and is gone was deleted, alone or with its pool: the page leaves for the pool,
    // which sends on to the overview when it is gone too.
    private async Task FollowAsync()
    {
        var plot = await plotService.GetAsync(PlotId, DisposalToken);

        if (plot is null && _plot is not null)
        {
            navigation.NavigateTo($"pools/{_plot.PoolId}");
            return;
        }

        _plot = plot;
        _isMissing = plot is null;

        await LoadLinksAsync();
        StateHasChanged();
    }

    // The pool's plots, what comes into the plot and what goes out of it, what would go with it, and its
    // months ahead.
    private async Task LoadLinksAsync()
    {
        _pool = _plot is null ? null : await poolService.GetAsync(_plot.PoolId, DisposalToken);
        _rules = await ruleService.GetPlotRulesAsync(PlotId, DisposalToken);
        _lines = await lineService.GetPlotLinesAsync(PlotId, DisposalToken);
        _counts = await plotService.GetDeletionCountsAsync(PlotId, DisposalToken) ?? default;

        // The month is asked for once: the months start in the one their number was counted from.
        var now = today.Month;
        _projection = await projectionQueries.GetPlotAsync(PlotId, MonthsToShow(now), now, DisposalToken);
    }

    // A year, or as far as the month the plot's target is to be reached in when that is later.
    private int MonthsToShow(Month now)
    {
        var toTheTarget = _plot?.TargetMonth is { } targetMonth ? now.MonthsUntil(targetMonth) + 1 : 0;

        return Math.Clamp(toTheTarget, ProjectionQueries.DefaultMonths, ProjectionQueries.MaxMonths);
    }
}