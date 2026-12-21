using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Layout;

/// <summary>
/// The sidebar: the overview, then the pools the user sees, with a button that asks for a new one and a menu
/// on every row. It loads the pools again whenever <see cref="ChangeNotifier"/> says they changed.
/// </summary>
public partial class NavMenu(PoolService poolService, ChangeNotifier changes) : CancellableComponent
{
    private List<Pool> _pools = [];
    private bool _isLoaded;

    // The one row that is being renamed or is asking whether to delete; every other row is a link.
    private (int PoolId, RowAction Action)? _openRow;

    /// <summary>
    /// Raised by the "New pool" button. The shell shows the dialog, outside the drawer the sidebar is on a narrow screen.
    /// </summary>
    [Parameter]
    public EventCallback OnNewPool { get; set; }

    private enum RowAction
    {
        Rename,
        Delete
    }

    protected override async Task OnInitializedAsync()
    {
        changes.Changed += OnChanged;

        _pools = await poolService.GetPoolsAsync(DisposalToken);
        _isLoaded = true;
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    internal static string SharedNote(Pool pool) => $"Shared with you to {(pool.CanEdit ? "edit" : "look at")}";

    private bool IsOpen(int poolId, RowAction action) => _openRow == (poolId, action);

    private void OpenRow(int poolId, RowAction action) => _openRow = (poolId, action);

    private void CloseRow() => _openRow = null;

    private Task SetColourAsync(Pool pool, Colour? colour) => poolService.SetColourAsync(pool.Id, colour, DisposalToken);

    private async Task RenameAsync(Pool pool, string name)
    {
        await poolService.RenameAsync(pool.Id, name, DisposalToken);
        CloseRow();
    }

    // A page that shows the deleted pool leaves by itself when it hears of the change.
    private async Task DeleteAsync(Pool pool)
    {
        await poolService.DeleteAsync(pool.Id, DisposalToken);
        CloseRow();
    }

    // A pool of the user's changed, here or on a page: the event comes from that code, so go back through the renderer.
    private void OnChanged(DataChange change)
    {
        if (change != DataChange.Pools) return;

        _ = InvokeAsync(async () =>
        {
            _pools = await poolService.GetPoolsAsync(DisposalToken);
            StateHasChanged();
        });
    }
}