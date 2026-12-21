using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// One pool: its name, colour and currency, where its plan starts, and its plots. The page changes the pool
/// through the services and follows what changes there, here or in the sidebar.
/// </summary>
public partial class PoolDetails(PoolService poolService, PlotService plotService, ChangeNotifier changes, NavigationManager navigation) : CancellableComponent
{
    private Pool? _pool;
    private DeletionCounts _counts;
    private bool _isMissing;
    private bool _isChangingOpening;
    private bool _isAddingPlot;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    [Parameter]
    public int PoolId { get; set; }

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

    // The pool or a plot of it changed, here or in the sidebar: the event comes from that code, so go back
    // through the renderer.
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

        StateHasChanged();
    }
}