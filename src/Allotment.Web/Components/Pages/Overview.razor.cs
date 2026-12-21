using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// The overview: the pools the signed-in user sees. A user with none is asked for the first one.
/// </summary>
public partial class Overview(PoolService poolService, ChangeNotifier changes) : CancellableComponent
{
    private List<Pool>? _pools;
    private bool _isAddingPool;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    protected override async Task OnInitializedAsync()
    {
        changes.Changed += OnChanged;

        _pools = await poolService.GetPoolsAsync(DisposalToken);
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // A pool changed, in the sidebar or in the dialog: the event comes from that code, so go back through the renderer.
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