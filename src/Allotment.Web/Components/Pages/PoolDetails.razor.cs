using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// One pool: its name, colour and currency, and in tabs its months ahead, where a month's money goes, how its
/// plan is connected, its plots with where its plan starts, its planned lines, its allotments, its accounts
/// with their records and the rules that explain a record. The months and the drawing can be shown in the
/// summary currency where the pool's own is another, and the address holds what the Flow tab draws, whether
/// the Months tab sets the plan beside the records, and a search the Records tab starts with. The tabs are
/// <see cref="PoolTabs"/>. The page changes the pool through the services and follows what changes there,
/// here or in the sidebar.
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

    private PoolSummary? _pool;
    private PoolProjection? _projection;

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

    // "Start again from this month" is for a plan that has started: one that starts later has its start on the Plots tab.
    private bool CanStartAgain => _pool is { CanEdit: true } && _pool.StartsOn <= today.Month;

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // The page instance is reused when the address changes from one pool to another.
    protected override async Task OnParametersSetAsync()
    {
        if (_pool?.Id != PoolId)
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

        if (_pool?.Id != PoolId)
        {
            _isChangingOpening = false;

            _pool = await poolService.GetAsync(PoolId, DisposalToken);
            _isMissing = _pool is null;
            _counts = await poolService.GetDeletionCountsAsync(PoolId, DisposalToken) ?? default;
            _projection = await projectionQueries.GetPoolAsync(PoolId, _months, token: DisposalToken);
            _summaryCurrency = await projectionQueries.GetSummaryCurrencyAsync(DisposalToken);
        }

        Show();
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

    private async Task SetMonthsAsync(int months)
    {
        _months = Math.Clamp(months, 1, ProjectionQueries.MaxMonths);
        _projection = await projectionQueries.GetPoolAsync(PoolId, _months, token: DisposalToken);

        Show();
    }

    // The pool, a plot of it or the plan changed, here or in the sidebar: the event comes from that code, so go
    // back through the renderer. The records change no month: only what goes with the pool is counted again,
    // and only where the change may be of this pool (D54).
    private void OnChanged(ChangeNotice notice)
    {
        if (notice.IsAny(DataChange.Pools, DataChange.Plots, DataChange.Plan))
        {
            _ = InvokeAsync(FollowAsync);
        }
        else if (notice.Is(DataChange.Records) && notice.MayConcern(PoolId))
        {
            _ = InvokeAsync(CountAsync);
        }
    }

    private async Task CountAsync()
    {
        _counts = await poolService.GetDeletionCountsAsync(PoolId, DisposalToken) ?? default;
        StateHasChanged();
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
        _projection = await projectionQueries.GetPoolAsync(PoolId, _months, token: DisposalToken);
        _summaryCurrency = await projectionQueries.GetSummaryCurrencyAsync(DisposalToken);

        Show();
        StateHasChanged();
    }
}