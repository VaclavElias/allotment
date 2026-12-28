namespace Allotment.Web.Components.Shared;

/// <summary>
/// The planned lines of a pool, on its page. It changes them through <see cref="PlannedLineService"/> and
/// loads them again whenever <see cref="ChangeNotifier"/> says the plan, a plot or a pool changed, here or
/// in another window: a line names its plots and, where it is another pool's, that pool.
/// </summary>
public partial class PoolLines(PlannedLineService lineService, ChangeNotifier changes) : CancellableComponent
{
    private static readonly PlannedLineKind[] _kinds = [PlannedLineKind.Income, PlannedLineKind.Commitment];

    private readonly LatestRequest _loads = new();
    private List<LineSummary>? _lines;
    private int _loadedPoolId;
    private PlannedLineKind? _addingKind;
    private LineSummary? _editing;
    private LineSummary? _changing;
    private int? _deletingId;

    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    private List<LineSummary> OtherLines => _lines?.FindAll(line => !line.IsOf(Pool.Id)) ?? [];

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // The page hands over a pool loaded anew after every change, so the lines are loaded once for each pool
    // and after that when the notifier says so.
    protected override async Task OnParametersSetAsync()
    {
        if (_loadedPoolId == Pool.Id) return;

        _loadedPoolId = Pool.Id;
        await LoadAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    private List<LineSummary> OwnLines(PlannedLineKind kind) => _lines?.FindAll(line => line.IsOf(Pool.Id) && line.Kind == kind) ?? [];

    // A change the user made takes no token: it is stored whatever page is shown by then. A line that was
    // gone already, by a change this window did not hear of, brings no notice: the lines are read again.
    private async Task DeleteAsync(LineSummary line)
    {
        var result = await lineService.DeleteAsync(line.Id);
        _deletingId = null;

        if (ChangeText.IsBehind(result))
        {
            await LoadAsync();
        }
    }

    // A line changed, or a plot or a pool that one names: the event comes from that code, so go back
    // through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        if (!notice.IsAny(DataChange.Plan, DataChange.Plots, DataChange.Pools)) return;

        InvokeFromOutside(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }

    // Also what the dialog of a line asks for when its save found the line changed meanwhile, by somebody
    // this page did not hear of. Two notices of one change ask once, and an answer that another load
    // overtook is dropped (D58).
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var lines = await lineService.GetPoolLinesAsync(Pool.Id, DisposalToken);

        if (_loads.IsLatest(request)) _lines = lines;
    }
}