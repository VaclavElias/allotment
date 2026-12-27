namespace Allotment.Web.Components.Shared;

/// <summary>
/// The planned lines of a pool, on its page. It changes them through <see cref="PlannedLineService"/> and
/// loads them again whenever <see cref="ChangeNotifier"/> says the plan or a plot changed.
/// </summary>
public partial class PoolLines(PlannedLineService lineService, ChangeNotifier changes) : CancellableComponent
{
    private static readonly PlannedLineKind[] _kinds = [PlannedLineKind.Income, PlannedLineKind.Commitment];

    private List<LineSummary>? _lines;
    private int _loadedPoolId;
    private PlannedLineKind? _addingKind;
    private LineSummary? _editing;
    private LineSummary? _changing;
    private int? _deletingId;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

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

    private async Task DeleteAsync(LineSummary line)
    {
        await lineService.DeleteAsync(line.Id, DisposalToken);
        _deletingId = null;
    }

    // A line changed, or a plot that a share names: the event comes from that code, so go back through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        if (!notice.IsAny(DataChange.Plan, DataChange.Plots)) return;

        _ = InvokeAsync(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }

    // Also what the dialog of a line asks for when its save found the line changed meanwhile, by somebody
    // this page did not hear of.
    private async Task LoadAsync() => _lines = await lineService.GetPoolLinesAsync(Pool.Id, DisposalToken);
}