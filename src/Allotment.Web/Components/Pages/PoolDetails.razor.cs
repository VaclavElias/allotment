using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// One pool: its name, colour and currency, and in tabs its months ahead, where a month's money goes, its plots
/// with where its plan starts, its planned lines and its allotments. The page changes the pool through the services and follows what
/// changes there, here or in the sidebar.
/// </summary>
public partial class PoolDetails(PoolService poolService, PlotService plotService, ProjectionService projectionService, ChangeNotifier changes, NavigationManager navigation) : CancellableComponent
{
    private const string MonthsTab = "months";
    private const string FlowTab = "flow";
    private const string PlotsTab = "plots";
    private const string LinesTab = "lines";
    private const string AllotmentsTab = "allotments";

    private static readonly (string Key, string Title)[] _tabs = [(MonthsTab, "Months"), (FlowTab, "Flow"), (PlotsTab, "Plots"), (LinesTab, "Lines"), (AllotmentsTab, "Allotments")];

    private Pool? _pool;
    private PoolProjection? _projection;
    private int _months = ProjectionService.DefaultMonths;
    private DeletionCounts _counts;
    private bool _isMissing;
    private bool _isChangingOpening;
    private bool _isAddingPlot;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    [Parameter]
    public int PoolId { get; set; }

    /// <summary>
    /// The tab the address asks for, as in "pools/4?tab=lines"; the months when it asks for none.
    /// </summary>
    [SupplyParameterFromQuery(Name = "tab")]
    private string? Tab { get; set; }

    private string ShownTab => Array.Exists(_tabs, tab => tab.Key == Tab) ? Tab ?? MonthsTab : MonthsTab;

    // "Start again from this month" is for a plan that has started: one that starts later has its start on the Plots tab.
    private bool CanStartAgain => _pool is { CanEdit: true } && _pool.StartsOn <= projectionService.CurrentMonth;

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // The page instance is reused when the address changes from one pool to another.
    protected override async Task OnParametersSetAsync()
    {
        if (_pool?.Id == PoolId) return;

        _isChangingOpening = false;
        _isAddingPlot = false;

        _pool = await poolService.GetAsync(PoolId, DisposalToken);
        _isMissing = _pool is null;
        _counts = await poolService.GetDeletionCountsAsync(PoolId, DisposalToken) ?? default;
        _projection = await projectionService.GetPoolAsync(PoolId, _months, token: DisposalToken);
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    private Task RenameAsync(string name) => poolService.RenameAsync(PoolId, name, DisposalToken);

    private Task SetColourAsync(Colour? colour) => poolService.SetColourAsync(PoolId, colour, DisposalToken);

    // The pool is gone after this, and the page leaves for the overview.
    private Task DeleteAsync() => poolService.DeleteAsync(PoolId, DisposalToken);

    private async Task SetOpeningAsync((Month Month, decimal Amount) opening)
    {
        await poolService.SetOpeningAsync(PoolId, opening.Month, opening.Amount, DisposalToken);
        _isChangingOpening = false;
    }

    private Task AddPlotAsync(string name) => plotService.CreateAsync(PoolId, name, DisposalToken);

    private string TabAddress(string tab) => tab == MonthsTab ? $"pools/{PoolId}" : $"pools/{PoolId}?tab={tab}";

    private async Task SetMonthsAsync(int months)
    {
        _months = Math.Clamp(months, 1, ProjectionService.MaxMonths);
        _projection = await projectionService.GetPoolAsync(PoolId, _months, token: DisposalToken);
    }

    // The pool, a plot of it or the plan changed, here or in the sidebar: the event comes from that code, so go
    // back through the renderer.
    private void OnChanged(DataChange change)
    {
        if (change is DataChange.Pools or DataChange.Plots or DataChange.Plan) _ = InvokeAsync(FollowAsync);
    }

    // A pool that was here and is gone was deleted, and the page leaves for the overview.
    private async Task FollowAsync()
    {
        var pool = await poolService.GetAsync(PoolId, DisposalToken);

        if (pool is null && _pool is not null)
        {
            navigation.NavigateTo("overview");
            return;
        }

        _pool = pool;
        _isMissing = pool is null;
        _counts = await poolService.GetDeletionCountsAsync(PoolId, DisposalToken) ?? default;
        _projection = await projectionService.GetPoolAsync(PoolId, _months, token: DisposalToken);

        StateHasChanged();
    }
}