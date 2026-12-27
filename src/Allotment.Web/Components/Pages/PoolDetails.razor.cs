using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// One pool: its name, colour and currency, and in tabs its months ahead, where a month's money goes, how its
/// plan is connected, its plots with where its plan starts, its planned lines, its allotments, its accounts
/// with their records and the rules that explain a record. The months and the drawing can be shown in the
/// summary currency where the pool's own is another, and the address holds what the Flow tab draws, whether
/// the Months tab sets the plan beside the records, and a search the Records tab starts with. The tabs are
/// <see cref="PoolTabs"/>. The page changes the pool through the services and follows what changes there,
/// here, in the sidebar or in another window. What it reads comes in one load, taken in together and only
/// where no later load was asked for (D58), and the months ahead are read for the tabs that draw them alone:
/// the plan's months and drawing, and the allotments, which say what each rule comes to in the month in hand.
/// </summary>
public partial class PoolDetails(PoolService poolService, ProjectionQueries projectionQueries, ChangeNotifier changes, NavigationManager navigation, Today today) : CancellableComponent
{
    private const string MonthsTab = PoolTabs.Months;
    private const string FlowTab = PoolTabs.Flow;
    private const string MapTab = PoolTabs.Map;
    private const string PlotsTab = PoolTabs.Plots;
    private const string LinesTab = PoolTabs.Lines;
    private const string AllotmentsTab = PoolTabs.Allotments;
    private const string RecordsTab = PoolTabs.Records;
    private const string RulesTab = PoolTabs.Rules;

    private readonly LatestRequest _loads = new();
    private PoolSummary? _pool;

    // The months ahead, with how many were asked for; null while no tab that draws them was shown since they
    // were read, or since something they depend on changed.
    private PoolProjection? _projection;
    private int _projectionMonths;

    // What the next load reads again whatever it has: the pool with what goes with it and the currency of
    // the totals, and the months. A load that is asked for meanwhile takes over what an older one owed.
    private bool _owesPool;
    private bool _owesMonths;

    // The pool the address asked for last, which the pool that is shown follows once it is read.
    private int? _askedPoolId;

    // What the Months and Flow tabs show: the projection as it is, or in the summary currency, with what it
    // was made from, so the same one is handed over until either changes.
    private PoolProjection? _shown;
    private PoolProjection? _shownIsOf;
    private string? _shownIn;
    private string? _summaryCurrency;
    private int _months = ProjectionQueries.DefaultMonths;

    // What the Flow tab drew last, the plan or the records and the month or the year: its link on another tab
    // leads back to that, for as long as the page shows this pool.
    private bool _flowIsReal;
    private Period? _flowOf;

    // What the Months tab showed last, the plan or the plan beside the records and of which year, kept likewise.
    private bool _monthsIsReal;
    private Period? _monthsOf;

    // The order the plots stand in where the plan is set beside the records. It is kept from pool to pool,
    // unlike the year: an order is no pool's own.
    private string? _monthsOrder;

    // Each income has a row of its own there, under what came in: kept from pool to pool as the order is, for
    // as long as the page is open, and not in the address.
    private bool _monthsShowsIncomes;
    private DeletionCounts _counts;
    private bool _isMissing;
    private bool _isChangingOpening;

    // How many records of a pool are not explained, as the tabs counted them and for the pool they counted,
    // for the Records tab.
    private (int PoolId, int Unexplained)? _unexplained;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    // The count is this pool's only where it says so: one that came for the pool before is not shown.
    private int? Unexplained => _unexplained is { } counted && counted.PoolId == _pool?.Id ? counted.Unexplained : null;

    [Parameter]
    public int PoolId { get; set; }

    /// <summary>
    /// The tab the address asks for, as in "pools/4?tab=lines"; the months when it asks for none.
    /// </summary>
    [SupplyParameterFromQuery(Name = "tab")]
    private string? Tab { get; set; }

    /// <summary>
    /// The currency the address asks the months and the drawing in, as in "pools/4?in=GBP": only the summary
    /// currency is followed, and anything else leaves the pool's own.
    /// </summary>
    [SupplyParameterFromQuery(Name = "in")]
    private string? In { get; set; }

    /// <summary>
    /// What the address asks the Flow tab to draw, as in "pools/4?tab=flow&amp;view=real": the records with
    /// "real", and the plan with anything else. On the Months tab "real" sets the plan beside the records.
    /// </summary>
    [SupplyParameterFromQuery(Name = "view")]
    private string? View { get; set; }

    /// <summary>
    /// The month or the year the address asks the Flow tab for, as in "pools/4?tab=flow&amp;of=2027-03" or
    /// "of=2027", and the year it asks the plan beside the records for; with none, each starts where it sees fit.
    /// </summary>
    [SupplyParameterFromQuery(Name = "of")]
    private string? Of { get; set; }

    /// <summary>
    /// The order of the plots where the Months tab sets the plan beside the records, as in
    /// "pools/4?view=real&amp;sort=name"; the order they were added in when it asks for none.
    /// </summary>
    [SupplyParameterFromQuery(Name = "sort")]
    private string? Sort { get; set; }

    /// <summary>
    /// The search the address asks the Records tab to start with, as in "pools/4?tab=records&amp;find=plot:food":
    /// a link from a total leads to the records it adds up. The tab takes it once, and it can be typed on.
    /// </summary>
    [SupplyParameterFromQuery(Name = "find")]
    private string? Find { get; set; }

    private string ShownTab => PoolTabs.KeyOf(Tab);

    /// <summary>
    /// How wide the page is: the months and the drawings have the room of a table, the lists that of a list.
    /// </summary>
    private string WidthClass => ShownTab is MonthsTab or FlowTab or MapTab ? "page-wide" : "page-narrow";

    // The tabs that show what the plan works out; the others show what was typed, in the currency it was typed in.
    private bool IsShownTabConvertible => ShownTab is MonthsTab or FlowTab;

    // The summary currency, where the pool's own is another: what the switch beside the name offers.
    private string? OtherCurrency => _pool is not null && _summaryCurrency is { } currency && currency != _pool.Currency ? currency : null;

    private bool IsInSummary => OtherCurrency is { } currency && string.Equals(In, currency, StringComparison.OrdinalIgnoreCase);

    // The Flow tab draws the records in the place of the plan, or the Months tab sets the plan beside them.
    private bool IsReal => ShownTab is FlowTab or MonthsTab && string.Equals(View, "real", StringComparison.OrdinalIgnoreCase);

    // The tabs that draw something of the months ahead. The drawing of the records reads its own figures, and
    // the plan beside the records takes of the months only the rates of its note.
    private bool DrawsMonths => ShownTab is MonthsTab or AllotmentsTab || (ShownTab == FlowTab && !IsReal);

    // "Start again from this month" is for a plan that has started: one that starts later has its start on the Plots tab.
    private bool CanStartAgain => _pool is { CanEdit: true } && _pool.StartsOn <= today.Month;

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // The page instance is reused when the address changes from one pool to another.
    protected override async Task OnParametersSetAsync()
    {
        var isAnotherPool = _askedPoolId != PoolId;
        _askedPoolId = PoolId;

        if (isAnotherPool)
        {
            _flowIsReal = false;
            _flowOf = null;
            _monthsIsReal = false;
            _monthsOf = null;
        }

        if (ShownTab == FlowTab)
        {
            _flowIsReal = IsReal;
            _flowOf = Period.Parse(Of);
        }
        else if (ShownTab == MonthsTab)
        {
            _monthsIsReal = IsReal;
            _monthsOf = Period.Parse(Of);

            // Only the plan beside the records has an order, so the plan alone says nothing of it.
            if (IsReal)
            {
                _monthsOrder = Sort;
            }
        }

        // Another pool is read whole, and a tab that draws the months reads them where they are not there.
        if (isAnotherPool || (DrawsMonths && _projection is null))
        {
            await LoadAsync();
        }

        Show();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // The header and the boxes act on the pool that is shown, which the address is ahead of while another
    // pool is read (D58). A change the user made takes no token: it is stored whatever page is shown by then.
    private Task RenameAsync(string name) => _pool is { } pool ? poolService.RenameAsync(pool.Id, name) : Task.CompletedTask;

    private Task SetColourAsync(Colour? colour) => _pool is { } pool ? poolService.SetColourAsync(pool.Id, colour) : Task.CompletedTask;

    // The pool is gone after this, and the page leaves for the overview.
    private Task DeleteAsync() => _pool is { } pool ? poolService.DeleteAsync(pool.Id) : Task.CompletedTask;

    private async Task SetOpeningAsync((Month Month, decimal Amount) opening)
    {
        if (_pool is not { } pool) return;

        await poolService.SetOpeningAsync(pool.Id, opening.Month, opening.Amount);
        _isChangingOpening = false;
    }

    // A tab keeps the currency that is shown, so it is still there on the way back to the months.
    private string TabAddress(string tab) => Address(tab, IsInSummary);

    // The Flow tab keeps what it drew last, the plan or the records and the month or the year, and the Months
    // tab what it showed.
    private string Address(string tab, bool inSummary) => tab == MonthsTab
        ? Address(tab, inSummary, _monthsIsReal, _monthsOf)
        : Address(tab, inSummary, _flowIsReal, _flowOf);

    // The plan, or the plan beside the records, of the year that was shown.
    private string MonthsAddress(bool isReal) => Address(MonthsTab, IsInSummary, isReal, _monthsOf);

    // The plan or the records, of the month or the year that is drawn.
    private string FlowAddress(bool isReal) => Address(FlowTab, IsInSummary, isReal, _flowOf);

    private string Address(string tab, bool inSummary, bool isReal, Period? of)
    {
        var query = new List<string>(5);

        if (tab != MonthsTab)
        {
            query.Add($"tab={tab}");
        }

        if (tab is FlowTab or MonthsTab && isReal)
        {
            query.Add("view=real");
        }

        // The plan's months start from this month, whatever was asked for: only the Flow tab and the plan
        // beside the records have a month or a year of their own.
        if ((tab == FlowTab || (tab == MonthsTab && isReal)) && of is { } period)
        {
            query.Add($"of={period}");
        }

        if (tab == MonthsTab && isReal && !string.IsNullOrWhiteSpace(_monthsOrder))
        {
            query.Add($"sort={Uri.EscapeDataString(_monthsOrder)}");
        }

        if (inSummary && OtherCurrency is { } currency)
        {
            query.Add($"in={currency}");
        }

        return query.Count == 0 ? $"pools/{PoolId}" : $"pools/{PoolId}?{string.Join('&', query)}";
    }

    // The drawing asks for another month or year: the address takes it in the place of the one it had, so the
    // way back in the browser leaves the tab and does not step through every month that was looked at.
    private void ShowFlowOf(Period period) => navigation.NavigateTo(Address(FlowTab, IsInSummary, IsReal, period), replace: true);

    // The plan beside the records is asked for another year, which the address takes in the same way.
    private void ShowMonthsOf(Period period) => navigation.NavigateTo(Address(MonthsTab, IsInSummary, true, period), replace: true);

    // Another order of the plots is asked for, which the address takes likewise.
    private void ShowMonthsInOrder(string? order)
    {
        _monthsOrder = order;
        navigation.NavigateTo(Address(MonthsTab, IsInSummary, true, _monthsOf), replace: true);
    }

    // The Flow tab loads its year anew for a new projection, so one is made only when there is something new.
    private void Show()
    {
        var currency = IsInSummary ? OtherCurrency : null;

        if (ReferenceEquals(_shownIsOf, _projection) && _shownIn == currency) return;

        _shownIsOf = _projection;
        _shownIn = currency;
        _shown = currency is null ? _projection : _projection?.In(currency);
    }

    // Another length is another load of the months, which finds that it has fewer or more than were asked for.
    private async Task SetMonthsAsync(int months)
    {
        _months = Math.Clamp(months, 1, ProjectionQueries.MaxMonths);

        await LoadAsync();
    }

    // The event comes from the code that made the change, so go back through the renderer. The months follow
    // any change of the plan, of the rates and of the currency of the totals, whatever the pool: a commitment
    // of one pool moves what a rule of a second gives to a plot of a third (D54). The records change no
    // month: only what goes with the pool is counted again, and only where the change may be of this pool.
    private void OnChanged(ChangeNotice notice)
    {
        if (notice.IsAny(DataChange.Pools, DataChange.Plots, DataChange.Plan, DataChange.Rates, DataChange.SummaryCurrency))
        {
            _ = InvokeAsync(() => FollowAsync(withMonths: true));
        }
        else if (notice.Is(DataChange.Records) && notice.MayConcern(PoolId))
        {
            _ = InvokeAsync(() => FollowAsync(withMonths: false));
        }
    }

    private async Task FollowAsync(bool withMonths)
    {
        _owesPool = true;
        _owesMonths |= withMonths;

        await LoadAsync();
        StateHasChanged();
    }

    // Reads what the page shows: the pool, what goes with it and the currency of the totals, where another
    // pool is asked for or a change says so, and the months where the tab draws them and they are not the
    // ones asked for. It reads into locals and takes the answer in together, the heading with its figures,
    // only where no later load was asked for (D58). Two notices of one change are one load.
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var poolId = PoolId;
        var months = _months;
        var isAnotherPool = _pool?.Id != poolId;
        var readsPool = _owesPool || isAnotherPool;
        var drawsMonths = DrawsMonths;
        var readsMonths = drawsMonths && (_owesMonths || isAnotherPool || _projection is null || _projectionMonths != months);

        var pool = readsPool ? await poolService.GetAsync(poolId, DisposalToken) : _pool;
        var counts = readsPool ? await poolService.GetDeletionCountsAsync(poolId, DisposalToken) ?? default : _counts;
        var summaryCurrency = readsPool ? await projectionQueries.GetSummaryCurrencyAsync(DisposalToken) : _summaryCurrency;
        var projection = readsMonths ? await projectionQueries.GetPoolAsync(poolId, months, token: DisposalToken) : _projection;

        if (!_loads.IsLatest(request)) return;

        _owesPool = false;
        _owesMonths = false;

        // A pool that was here and is gone was deleted, and the page leaves for the overview.
        if (pool is null && !isAnotherPool)
        {
            navigation.NavigateTo("overview");
            return;
        }

        _isChangingOpening &= !isAnotherPool;

        _pool = pool;
        _isMissing = pool is null;
        _counts = counts;
        _summaryCurrency = summaryCurrency;

        // Months that no tab draws are not kept: they would be out of date by the time one does.
        _projection = drawsMonths ? projection : null;
        _projectionMonths = months;

        Show();

        // The tab became one that draws the months while this was read: they are read now.
        if (pool is not null && _projection is null && DrawsMonths) await LoadAsync();
    }
}