namespace Allotment.Web.Components.Shared;

/// <summary>
/// Where the records say a pool's money really went in a month or in a year, on its page: a
/// <see cref="FlowDrawing"/> of what <see cref="RecordedFlow"/> makes of the sums. <see cref="RecordedQueries"/>
/// adds the records up, in the pool's currency or in the one the page shows, and is asked again whenever
/// <see cref="ChangeNotifier"/> says a record of the pool changed, or the plan, a plot, a pool or a rate,
/// since the sums name the lines and the plots and convert with the rates. Which month or year is drawn is
/// the page's to say, from its address, and the arrows ask the page for another.
/// </summary>
public partial class PoolRealFlow(RecordedQueries recordedQueries, ChangeNotifier changes, Today today) : CancellableComponent
{
    private readonly LatestRequest _loads = new();
    private PoolRecorded? _recorded;

    // What is drawn was brought within the months the records cover since the page asked for it.
    private bool _isSettled;
    private bool _isPlaced;
    private string? _loadedIn;
    private Period? _placedBy;
    private Period _shown;

    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    /// <summary>
    /// The currency the page shows the drawing in; the pool's own when it says none.
    /// </summary>
    [Parameter]
    public string? Currency { get; set; }

    /// <summary>
    /// The month or the year to draw, as near as the records have it; with none, this month, or the last
    /// month that has a record where that is earlier.
    /// </summary>
    [Parameter]
    public Period? Period { get; set; }

    /// <summary>
    /// Another month or year is asked for: whoever shows the drawing hands it back as <see cref="Period"/>.
    /// </summary>
    [Parameter]
    public EventCallback<Period> OnPeriod { get; set; }

    /// <summary>
    /// What stands at the start of the bar above the drawing: the switch between the plan and the records.
    /// </summary>
    [Parameter]
    public RenderFragment? Lead { get; set; }

    private Month Now => today.Month;

    private bool IsYear => _shown.IsYear;

    // The months that can be shown run from the first record to this month, or to the last record where
    // one is dated later.
    private PeriodRange Range => RecordedFlow.Range(_recorded, Now);

    private string Span => IsYear ? "year" : "month";

    // The year that is not over yet is a year to date.
    private string Label => IsYear && _shown.Year == Now.Year ? $"{_shown.Name} so far" : _shown.Name;

    private string RecordsAddress => PoolAddress.Of(Pool.Id, PoolTab.Records);

    // What is said where an account keeps another currency than the drawing's: the rate, and that it is today's.
    private string? ConvertedText => _recorded is { ConvertedCurrencies.Count: > 0 } recorded
        ? $" The records of an account in {string.Join(" or ", recorded.ConvertedCurrencies)} are converted at the rate in use today, not at the rate of their day: {RateText.Of(recorded.Rates, recorded.ConvertedCurrencies, recorded.Currency)}."
        : null;

    protected override void OnInitialized() => changes.Changed += OnChanged;

    protected override async Task OnParametersSetAsync()
    {
        if (_isPlaced && _loadedIn == Currency && _placedBy == Period) return;

        _isPlaced = true;
        _loadedIn = Currency;
        _placedBy = Period;

        _shown = Period ?? Core.Period.Of(Now);
        _isSettled = false;

        await LoadAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // The records are added up for what is asked, which says from when to when there are any, and once more
    // where that moves what is drawn. The sums are taken in with the month or the year they are of, and only
    // where nothing else was asked for meanwhile (D58): what is drawn settles on no answer that was dropped.
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var asked = _shown;
        var recorded = await ReadAsync(asked);

        if (!_loads.IsLatest(request)) return;

        var placed = Placed(recorded, asked);

        if (placed != asked)
        {
            recorded = await ReadAsync(placed);

            if (!_loads.IsLatest(request)) return;
        }

        _recorded = recorded;
        _shown = placed;
        _isSettled = true;
    }

    private Task<PoolRecorded?> ReadAsync(Period period) => recordedQueries.GetPoolAsync(Pool.Id, period.First, period.Last, Currency, DisposalToken);

    // What is asked for, brought within the months the records cover, and with nothing asked for, a pool
    // whose records stop before this month starts at the last month that has any: that once, and not again
    // when a change brings the sums anew.
    private Period Placed(PoolRecorded? recorded, Period asked)
    {
        if (recorded?.First is null) return asked;

        var wanted = !_isSettled && Period is null ? RecordedFlow.Start(recorded, Now) : asked;

        return RecordedFlow.Range(recorded, Now).Within(wanted);
    }

    // A year starts as the year of the month that was shown, and a month as one of the year's.
    private Task SetSpanAsync(bool isYear) => OnPeriod.InvokeAsync(isYear ? Range.AsYear(_shown) : Range.AsMonth(_shown));

    private bool CanStep(int by) => Range.CanStep(_shown, by);

    private async Task StepAsync(int by)
    {
        if (!CanStep(by)) return;

        await OnPeriod.InvokeAsync(Range.Step(_shown, by));
    }

    private Task GoToNowAsync() => OnPeriod.InvokeAsync(Range.AtNow(IsYear));

    // A record of the pool, a line, a plot, a pool or a rate changed: the event comes from that code, so go
    // back through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        var isOfThePlan = notice.IsAny(DataChange.Plan, DataChange.Plots, DataChange.Pools, DataChange.Rates);

        if (!isOfThePlan && !(notice.Is(DataChange.Records) && notice.MayConcern(Pool.Id))) return;

        InvokeFromOutside(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }
}