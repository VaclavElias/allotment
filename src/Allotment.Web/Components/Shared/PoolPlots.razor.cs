namespace Allotment.Web.Components.Shared;

/// <summary>
/// The plots of a pool, on its page, by name: a plot is added, and each is recoloured, renamed and deleted from
/// its row, through <see cref="PlotService"/>, and says what uses it. The page hands over the pool loaded anew
/// after every change of the pool or the plan. What uses the plots is counted for the pool once, and again
/// whenever <see cref="ChangeNotifier"/> says a change of the plan, of a plot or of the records may be of
/// this pool, here or in another window (D54). The box that adds a plot stays, so several are added in a row.
/// </summary>
public partial class PoolPlots(PlotService plotService, ChangeNotifier changes) : CancellableComponent
{
    private readonly LatestRequest _loads = new();
    private bool _isAdding;
    private int? _renamingId;
    private int? _deletingId;
    private DeletionCounts _counts;

    // What uses each plot, and the pool it was counted for: nothing is said until it is counted.
    private Dictionary<int, PlotUse>? _uses;
    private int? _countedPoolId;

    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    /// <summary>
    /// Says that a plot was gone already when it was to be deleted, by a change this window did not hear of:
    /// the page, which read the pool with its plots, reads it again.
    /// </summary>
    [Parameter]
    public EventCallback OnChangedMeanwhile { get; set; }

    // By name, as a list that is looked through is: the Months tab keeps the order the plots were added in.
    private IEnumerable<PlotSummary> Plots => Pool.Plots.OrderBy(plot => plot.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(plot => plot.Id);

    protected override void OnInitialized() => changes.Changed += OnChanged;

    protected override async Task OnParametersSetAsync()
    {
        if (_countedPoolId == Pool.Id) return;

        _countedPoolId = Pool.Id;
        await CountAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // What uses a plot, in words: only what there is of it, and a plot nothing uses says so. Its records come
    // after, as a link, so the words end with the dot that stands before them.
    private string? UseOf(int plotId)
    {
        if (_uses is null) return "\u00A0";

        if (!_uses.TryGetValue(plotId, out var use) || use.IsNone) return "Not used yet";

        List<string> parts = [];

        if (use.Commitments > 0)
        {
            parts.Add(Plural.Of(use.Commitments, "commitment", "commitments"));
        }

        if (use.Allotments > 0)
        {
            parts.Add(Plural.Of(use.Allotments, "allotment", "allotments"));
        }

        if (use.Records > 0)
        {
            parts.Add("");
        }

        return string.Join(" \u00B7 ", parts);
    }

    // How many records a plot has, in words, where it has any.
    private string? RecordsOf(int plotId) =>
        _uses is not null && _uses.TryGetValue(plotId, out var use) && use.Records > 0 ? Plural.Of(use.Records, "record", "records") : null;

    // The Records tab with a plot's records, of every month: the plot is named by its id (D59).
    private string RecordsAddressOf(PlotSummary plot) => PoolAddress.OfRecords(Pool.Id, plot.Id);

    // A change the user made takes no token: it is stored whatever page is shown by then. The box is
    // emptied in the browser as its form is sent (boxes.js), and is left alone here: an answer that emptied
    // it would take with it the first letters of the next plot.
    private Task AddAsync(string name) => plotService.CreateAsync(Pool.Id, name);

    private Task SetColourAsync(int plotId, Colour? colour) => plotService.SetColourAsync(plotId, colour);

    private void Rename(int plotId)
    {
        _renamingId = plotId;
        _deletingId = null;
    }

    private async Task RenameAsync(int plotId, string name)
    {
        await plotService.RenameAsync(plotId, name);
        _renamingId = null;
    }

    // The question says what goes with the plot, so that is counted before it is asked.
    private async Task AskDeleteAsync(int plotId)
    {
        _counts = await plotService.GetDeletionCountsAsync(plotId, DisposalToken) ?? default;
        _deletingId = plotId;
        _renamingId = null;
    }

    private async Task DeleteAsync(int plotId)
    {
        var result = await plotService.DeleteAsync(plotId);
        _deletingId = null;

        if (ChangeText.IsBehind(result))
        {
            await OnChangedMeanwhile.InvokeAsync();
        }
    }

    // A line, a rule or a record that may be of this pool changed, or a plot: the event comes from that
    // code, so go back through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        if (!notice.IsAny(DataChange.Plan, DataChange.Plots, DataChange.Records) || !notice.MayConcern(Pool.Id)) return;

        InvokeFromOutside(async () =>
        {
            await CountAsync();
            StateHasChanged();
        });
    }

    // Two notices of one change ask once, and an answer that another count overtook is dropped (D58).
    private async Task CountAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var uses = await plotService.GetUsesAsync(Pool.Id, DisposalToken);

        if (_loads.IsLatest(request)) _uses = uses;
    }
}