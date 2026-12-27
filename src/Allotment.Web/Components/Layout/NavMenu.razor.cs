using Allotment.Web.Components.Shared;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.WebUtilities;

namespace Allotment.Web.Components.Layout;

/// <summary>
/// The sidebar: the overview, then the pools the user sees, with a button that asks for a new one and a menu
/// on every row. It loads the pools again whenever <see cref="ChangeNotifier"/> says they changed. From a
/// pool's page, the link of another pool leads to the tab that is shown. On a plot's page the plot's pool is
/// marked, and the link of another pool leads to its plots.
/// </summary>
public partial class NavMenu(PoolService poolService, PlotService plotService, ChangeNotifier changes, NavigationManager navigation) : CancellableComponent
{
    // What a pool's page has in its address that another pool's page can show as well: the tab, the plan or
    // the records, the month or the year, and the order of the plots. The currency shown is the pool's own matter and stays behind.
    private static readonly string[] _kept = ["tab", "view", "of", "sort"];

    private readonly LatestRequest _loads = new();
    private List<PoolSummary> _pools = [];
    private bool _isLoaded;

    // The pool of the plot whose page is shown, which is marked as it is on its own page; null on any other
    // page. A plot stays in its pool, so the pool of one that was shown is not asked for again.
    private int? _plotPoolId;
    private readonly Dictionary<int, int> _plotPools = [];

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

        await LoadAsync();
        await FollowAsync();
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

    internal static string SharedNote(PoolSummary pool) => $"Shared with you to {(pool.CanEdit ? "edit" : "look at")}";

    // Where a pool's link leads: to its page, from another pool's page to the tab shown there, and from the
    // page of another pool's plot to its plots. The link of the pool on the page leads to its first tab, as it
    // always did.
    private string HrefOf(PoolSummary pool)
    {
        if (_plotPoolId is { } plotPoolId && plotPoolId != pool.Id) return PoolTabs.AddressOf(pool.Id, PoolTabs.Plots);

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

    // A change the user made takes no token: it is stored whatever page is shown by then.
    private Task SetColourAsync(PoolSummary pool, Colour? colour) => poolService.SetColourAsync(pool.Id, colour);

    private async Task RenameAsync(PoolSummary pool, string name)
    {
        await poolService.RenameAsync(pool.Id, name);
        CloseRow();
    }

    // A page that shows the deleted pool leaves by itself when it hears of the change.
    private async Task DeleteAsync(PoolSummary pool)
    {
        await poolService.DeleteAsync(pool.Id);
        CloseRow();
    }

    // The links follow the page: the event comes from the navigation, so go back through the renderer.
    private void OnLocationChanged(object? sender, LocationChangedEventArgs location) => _ = InvokeAsync(async () =>
    {
        await FollowAsync();
        StateHasChanged();
    });

    // Finds the pool of the plot the address is the page of, as in "plots/12". An answer that comes after the
    // page moved on is of another page, and is dropped.
    private async Task FollowAsync()
    {
        var address = navigation.Uri;
        var path = navigation.ToBaseRelativePath(address).Split('#')[0].Split('?', 2)[0].Split('/');

        if (path is not ["plots", var shown] || !int.TryParse(shown, out var plotId))
        {
            _plotPoolId = null;
            return;
        }

        if (!_plotPools.TryGetValue(plotId, out var poolId))
        {
            if (await plotService.GetAsync(plotId, DisposalToken) is not { } plot)
            {
                if (address == navigation.Uri) _plotPoolId = null;

                return;
            }

            poolId = _plotPools[plotId] = plot.PoolId;
        }

        if (address == navigation.Uri) _plotPoolId = poolId;
    }

    // A pool of the user's changed, here, on a page or in another window: the event comes from that code, so
    // go back through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        if (!notice.Is(DataChange.Pools)) return;

        _ = InvokeAsync(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }

    // Two notices of one change ask once, and an answer that another load overtook is dropped (D58).
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var pools = await poolService.GetPoolsAsync(DisposalToken);

        if (!_loads.IsLatest(request)) return;

        _pools = pools;
        _isLoaded = true;
    }
}