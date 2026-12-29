namespace Allotment.Web.Components.Shared;

/// <summary>
/// The pool's Records tab: the accounts at a bank (<see cref="PoolBankAccounts"/>) and under them the records
/// that <see cref="RecordListView"/> asks for (<see cref="RecordList"/>), those of one month, of every month
/// or those that are not explained yet, money in, money out or both, with a search among them, or those of
/// one plot that a link asked for by its id. What the line above the rows says is
/// <see cref="RecordListText"/>'s. It reads everything the tab shows, through
/// <see cref="BankAccountService"/> and <see cref="RecordQueries"/>, and loads it again whenever
/// <see cref="ChangeNotifier"/> says a record changed, or the plan or a plot, since a record names the line it
/// pays and the plots it is given to: a change that names its pools is heard only where it names this one
/// (D54). How many records are not explained is counted by the tabs and handed over (<see cref="Unexplained"/>).
/// </summary>
public partial class PoolRecords(BankAccountService accountService, RecordQueries recordQueries, ChangeNotifier changes, Today today) : CancellableComponent
{
    // How long the typing of a search must have stopped before the list follows it.
    private static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(300);

    // The whole tab is loaded on its own, and the list under a filter on its own: each takes the answer to
    // its last load alone.
    private readonly LatestRequest _loads = new();
    private readonly LatestRequest _listLoads = new();
    private readonly TypingPause _typing = new(_searchDelay);

    private List<BankAccountSummary>? _accounts;
    private List<RecordSummary>? _records;
    private int _loadedPoolId;
    private bool _isAddingRecord;

    // Which records are listed: it changes in ShowAsync, and in SearchAsync as a search is typed.
    private RecordListView _view = new();

    // The search and the plot the address asked for that were taken last, so that each is taken once.
    private (string? Find, int? PlotId, int? LineId) _asked;

    // The examples of searches under the box, while they are shown. They are made when they are asked for and
    // stay as they are, so the list they are tried on does not change them.
    private List<SearchExample>? _examples;
    private List<RecordOffer> _offers = [];
    private bool _isShowingOffers;

    // What repeats with no planned line, and the planned line that is being made of one.
    private readonly RepeatPlanning _planning = new();

    // The account the last record was typed into, which the next one starts in: kept while the tab is shown.
    private int? _lastAccountId;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    /// <summary>
    /// A search to start with, which a link brought, as a total's does: it stands in the box as if it were
    /// typed, among the records of every month, and can be typed on.
    /// </summary>
    [Parameter]
    public string? Find { get; set; }

    /// <summary>
    /// A plot to start with, by its id, which a link from a figure of the plot brought: the records given to
    /// it or paying a commitment out of it are listed, of every month, so they are the ones the figure
    /// counted whatever another plot is called (D59). It is said under the search, and can be let go.
    /// </summary>
    [Parameter]
    public int? PlotId { get; set; }

    /// <summary>
    /// A planned line to start with, by its id, which a link from a count of its records brought: the records
    /// that pay it, or are the income it is, are listed, of every month. It is said under the search, and can
    /// be let go.
    /// </summary>
    [Parameter]
    public int? LineId { get; set; }

    /// <summary>
    /// How many records of the pool are not explained yet, as the tabs counted them: the page counts them
    /// once (D54). Null until they are counted.
    /// </summary>
    [Parameter]
    public int? Unexplained { get; set; }

    private Month ThisMonth => today.Month;

    private bool HasAccounts => _accounts is { Count: > 0 };

    private string NewRecordTitle => IsReadOnly ? ReadOnlyUser.CannotAdd : HasAccounts ? "New record" : "Add an account first";

    // A record typed into the month of today starts with today, and into another month with its first day.
    private DateOnly NewRecordDay
    {
        get
        {
            var day = today.Date;

            return _view.Month == Month.Of(day) ? day : _view.Month.FirstDay;
        }
    }

    // The plot whose records are listed, where it is one of the pool's own: another pool's has no name here.
    private PlotSummary? ShownPlot => Pool.Plots.FirstOrDefault(plot => plot.Id == _view.PlotId);

    // The name of the planned line whose records are listed, as the first of them says it.
    private string? ShownLineName => _records?.Select(record => record.Line?.Name).FirstOrDefault(name => name is not null);

    // Of every month only the newest are listed: true where the list is as long as it can be.
    private bool IsCutShort => _view.ShowsYears && _records?.Count == RecordQueries.MostShown;

    private string Summary => RecordListText.Summary(_records ?? [], _view.Shown, _view.IsNarrowed, IsCutShort, Unexplained);

    private string NothingText => HasAccounts
        ? RecordListText.Nothing(_view.Shown, _view.Direction, _view.IsSearching ? _view.Search : null, _view.Month, _view.PlotId is not null || _view.LineId is not null)
        : "A record is in an account: add an account first.";

    private string RepeatsText => $"{Plural.Sentence(Plural.Of(_planning.FoundRepeats.Count, "payment repeats", "payments repeat"))} with no planned line.";

    private string OffersText => $"{Plural.Sentence(Plural.Of(_offers.Count, "record looks", "records look"))} like the payment of a planned line.";

    protected override void OnInitialized()
    {
        _view = new() { Month = ThisMonth };
        changes.Changed += OnChanged;
    }

    // The page hands over a pool loaded anew after every change, so the accounts and the records are loaded
    // once for each pool and after that when the notifier says so. What the address asks for is taken once:
    // a search stands in the box as if it were typed and a plot under it, among the records of every month.
    protected override async Task OnParametersSetAsync()
    {
        var isAsked = (Find != _asked.Find && RecordSearch.IsAny(Find)) || (PlotId != _asked.PlotId && PlotId is not null) || (LineId != _asked.LineId && LineId is not null);
        _asked = (Find, PlotId, LineId);

        var isShown = isAsked && Show(_view.Asked(Find, PlotId, LineId));

        if (_loadedPoolId != Pool.Id)
        {
            _loadedPoolId = Pool.Id;
            await LoadAsync();
        }
        else if (isShown)
        {
            await LoadRecordsAsync();
        }
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // The accounts, what is offered and what repeats, and after them the records listed. Two notices of one
    // change ask once, and an answer that another load overtook is dropped (D58).
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var poolId = _loadedPoolId;
        var canEdit = Pool.CanEdit;
        var accounts = await accountService.GetPoolAccountsAsync(poolId, DisposalToken);
        List<RecordOffer> offers = canEdit ? await recordQueries.GetLineOffersAsync(poolId, DisposalToken) : [];
        List<Repeat> repeats = canEdit ? await recordQueries.GetRepeatsAsync(poolId, DisposalToken) : [];

        if (!_loads.IsLatest(request)) return;

        _accounts = accounts;
        _offers = offers;
        _planning.Take(repeats);

        await LoadRecordsAsync();
    }

    // The records shown. The view is read when the load goes on, so it is the last one asked for, and a list
    // that comes back after another was asked for is dropped (D58).
    private async Task LoadRecordsAsync()
    {
        if (await _listLoads.BeginAsync() is not { } request) return;

        var records = await recordQueries.GetPoolRecordsAsync(_loadedPoolId, _view.Filter, DisposalToken);

        if (!_listLoads.IsLatest(request)) return;

        _records = records;
    }

    // Another view of the records: a month, a switch, an example of a search, an account's records, the
    // month of a statement that was read, or the plot let go.
    private async Task ShowAsync(RecordListView view)
    {
        if (Show(view))
        {
            await LoadRecordsAsync();
        }
    }

    // Takes another view, and says whether it is another: a search that waits for the typing to stop is
    // over with it, since the list is asked for anyway.
    private bool Show(RecordListView view)
    {
        if (view == _view) return false;

        _view = view;
        _typing.Cancel();

        return true;
    }

    // The list follows what is typed once the typing has stopped for a moment, so a word is not asked for
    // letter by letter.
    private async Task SearchAsync(string text)
    {
        _view = _view with { Search = text };

        if (await _typing.WaitAsync(DisposalToken))
        {
            await LoadRecordsAsync();
        }
    }

    private void ToggleExamples() => _examples = _examples is null
        ? RecordSearchExamples.For(Pool, (_accounts ?? []).Select(account => account.Name).ToList(), _records?.FirstOrDefault(), today.Date)
        : null;

    // An account or a record changed, or a planned line or a plot that a record names, of this pool or of
    // one that is not said (D54): the event comes from that code, so go back through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        if (!notice.IsAny(DataChange.Records, DataChange.Plan, DataChange.Plots) || !notice.MayConcern(_loadedPoolId)) return;

        InvokeFromOutside(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }
}