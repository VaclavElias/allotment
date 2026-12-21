using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// One plot: its name and colour, what it starts with, what it saves towards, what comes into it and what goes out of it. The page changes the plot
/// through the service and follows what changes there.
/// </summary>
public partial class PlotDetails(PlotService plotService, PlannedLineService lineService, AllotmentRuleService ruleService, ChangeNotifier changes, NavigationManager navigation) : CancellableComponent
{
    private Plot? _plot;
    private List<PlannedLine> _lines = [];
    private List<AllotmentRule> _rules = [];
    private DeletionCounts _counts;
    private bool _isMissing;
    private bool _isChangingOpening;
    private bool _isChangingTarget;

    [Parameter]
    public int PlotId { get; set; }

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
    private void OnChanged(DataChange change)
    {
        if (change is DataChange.Pools or DataChange.Plots or DataChange.Plan) _ = InvokeAsync(FollowAsync);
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

    // What comes into the plot and what goes out of it, and what would go with it.
    private async Task LoadLinksAsync()
    {
        _rules = await ruleService.GetPlotRulesAsync(PlotId, DisposalToken);
        _lines = await lineService.GetPlotLinesAsync(PlotId, DisposalToken);
        _counts = await plotService.GetDeletionCountsAsync(PlotId, DisposalToken) ?? default;
    }
}