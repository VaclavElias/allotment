using Allotment.Web.Components.Shared;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.WebUtilities;

namespace Allotment.Web.Components.Layout;

/// <summary>
/// The sidebar: the overview, then the pools the user sees, with a button that asks for a new one and a menu
/// on every row. It loads the pools again whenever <see cref="ChangeNotifier"/> says they changed. From a
/// pool's page, the link of another pool leads to the tab that is shown.
/// </summary>
public partial class NavMenu(PoolService poolService, ChangeNotifier changes, NavigationManager navigation) : CancellableComponent
{
    // What a pool's page has in its address that another pool's page can show as well: the tab, the plan or
    // the records, the month or the year, and the order of the plots. The currency shown is the pool's own matter and stays behind.
    private static readonly string[] _kept = ["tab", "view", "of", "sort"];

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
        navigation.LocationChanged += OnLocationChanged;

        _pools = await poolService.GetPoolsAsync(DisposalToken);
        _isLoaded = true;
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            changes.Changed -= OnChanged;
            navigation.LocationChanged -= OnLocationChanged;
        }

        base.Dispose(isDisposing);
    }

    internal static string SharedNote(Pool pool) => $"Shared with you to {(pool.CanEdit ? "edit" : "look at")}";

    // Where a pool's link leads: to its page, and from another pool's page to the tab shown there. The link
    // of the pool on the page leads to its first tab, as it always did.
    private string HrefOf(Pool pool)
    {
        var address = navigation.ToBaseRelativePath(navigation.Uri).Split('#')[0].Split('?', 2);
        var path = address[0].Split('/');

        if (address.Length < 2 || path is not ["pools", var shown] || !int.TryParse(shown, out var shownId) || shownId == pool.Id) return $"pools/{pool.Id}";

        var query = QueryHelpers.ParseQuery(address[1]);
        var kept = _kept.Where(query.ContainsKey).ToDictionary(name => name, name => (string?)query[name].ToString());

        return QueryHelpers.AddQueryString($"pools/{pool.Id}", kept);
    }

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

    // The links follow the page: the event comes from the navigation, so go back through the renderer.
    private void OnLocationChanged(object? sender, LocationChangedEventArgs location) => _ = InvokeAsync(StateHasChanged);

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