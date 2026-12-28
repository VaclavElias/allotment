namespace Allotment.Web.Components.Shared;

/// <summary>
/// Where the plan says a pool's money goes in a month or in a year, on its page: a <see cref="FlowDrawing"/>
/// of what <see cref="PlannedFlow"/> makes of the months. The page loads the projection of the months ahead
/// and hands it over, in the pool's currency or in the one the page shows it in, and a year is asked for
/// here, in the same currency, since it can start before them. Which month or year is drawn is the page's to
/// say, from its address, and the arrows ask the page for another, within what <see cref="PeriodRange"/>
/// says there is. The names of what comes in and of the plots of other pools come from the lines and the
/// rules, which are loaded here and again, with the year, whenever <see cref="ChangeNotifier"/> says the
/// plan, a plot, a pool or a rate changed, here or in another window.
/// </summary>
public partial class PoolFlow(PlannedLineService lineService, AllotmentRuleService ruleService, ProjectionQueries projectionQueries, ChangeNotifier changes, Today today) : CancellableComponent
{
    private readonly LatestRequest _loads = new();
    private readonly LatestRequest _yearLoads = new();
    private List<LineSummary>? _lines;
    private List<RuleSummary>? _rules;
    private int _loadedPoolId;

    // What is drawn, as near to what was asked for as the plan has it: a month among the months ahead, or a year.
    private Period _shown;

    // A year is added up in the place of a month: the months of the one that is drawn, as far as the plan
    // covers them. What a year's months depend on besides the plan is the year, the currency and the month
    // the plan starts in: what was asked for last, and what the months that are drawn are of, so the year's
    // name and its sums change together (D58).
    private IReadOnlyList<Monthly<ProjectedPool>> _yearMonths = [];
    private (int Year, string Currency, Month StartsOn)? _yearAsked;
    private (int Year, string Currency, Month StartsOn)? _yearIsOf;

    [Parameter, EditorRequired]
    public required PoolProjection Projection { get; set; }

    /// <summary>
    /// The month or the year to draw, as near as the plan has it; with none, the first of the months ahead.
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

    private PoolSummary Pool => Projection.Pool;

    private bool IsYear => _shown.IsYear;

    // A month can be drawn of the months ahead, and a year from the one the plan starts in, as far ahead as
    // the months can be asked for.
    private PeriodRange Range
    {
        get
        {
            var now = today.Month;

            return Projection.Months.Count == 0
                ? new PeriodRange(now, now, now)
                : new PeriodRange(Projection.Months[0].Month, Projection.Months[^1].Month, now, Pool.StartsOn.Year, now.Year + (ProjectionQueries.MaxMonths / 12) - 1);
        }
    }

    // The period whose months are drawn, which the year asked for is ahead of while its months are read.
    private Period Drawn => IsYear && _yearIsOf is { } of ? Core.Period.OfYear(of.Year) : _shown;

    // The months the drawing adds up: the one shown, or those of the year shown.
    private IReadOnlyList<Monthly<ProjectedPool>> MonthsShown => IsYear ? _yearMonths : Projection.Months.Where(month => month.Month == _shown.First).ToList();

    // What an address takes so that the page it leads to is shown in the same currency: nothing for the pool's own.
    private string? ShownIn => Projection.IsConverted ? Projection.Currency : null;

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // The page hands over a projection worked out anew after every change, so the names are loaded once for
    // each pool and after that when the notifier says so. What is asked for is drawn as near as the plan has
    // it: a year from the one the plan starts in, and a month among the months ahead.
    protected override async Task OnParametersSetAsync()
    {
        var range = Range;
        _shown = range.Within(Period ?? Core.Period.Of(range.First));

        if (_loadedPoolId != Pool.Id)
        {
            _loadedPoolId = Pool.Id;
            await LoadAsync();
        }

        if (IsYear && _yearAsked != (_shown.Year, Projection.Currency, Pool.StartsOn))
        {
            await LoadYearAsync();
        }
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // Two notices of one change ask once, and an answer that another load overtook is dropped (D58).
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var lines = await lineService.GetPoolLinesAsync(Pool.Id, DisposalToken);
        var rules = await ruleService.GetPoolRulesAsync(Pool.Id, DisposalToken);

        if (!_loads.IsLatest(request)) return;

        _lines = lines;
        _rules = rules;
    }

    // The months of the year asked for, from January or from where the plan starts when that is later. They
    // are taken in with the year they are of, and only where no later year was asked for: an answer that
    // comes late would stand under the later year's name.
    private async Task LoadYearAsync()
    {
        var asked = (_shown.Year, Projection.Currency, Pool.StartsOn);
        _yearAsked = asked;

        if (await _yearLoads.BeginAsync() is not { } request) return;

        var january = new Month(asked.Year, 1);
        var december = new Month(asked.Year, 12);
        var first = asked.StartsOn > january ? asked.StartsOn : january;
        IReadOnlyList<Monthly<ProjectedPool>> months = first > december
            ? []
            : (await projectionQueries.GetPoolAsync(Pool.Id, first.MonthsUntil(december) + 1, first, DisposalToken))?.In(asked.Currency).Months ?? [];

        if (!_yearLoads.IsLatest(request)) return;

        _yearIsOf = asked;
        _yearMonths = months;
    }

    // A year starts as the year of the month that was shown, and a month as one of the year's.
    private Task SetSpanAsync(bool isYear) => OnPeriod.InvokeAsync(isYear ? Range.AsYear(_shown) : Range.AsMonth(_shown));

    private bool CanStep(int by) => Range.CanStep(_shown, by);

    private async Task StepAsync(int by)
    {
        if (!CanStep(by)) return;

        await OnPeriod.InvokeAsync(Range.Step(_shown, by));
    }

    private async Task GoToNowAsync()
    {
        if (!Range.CanGoToNow(IsYear)) return;

        await OnPeriod.InvokeAsync(Range.AtNow(IsYear));
    }

    // A line, a rule, a plot, a pool or a rate changed: the event comes from that code, so go back through
    // the renderer. The months ahead come from the page, which hears the same; a year's are read here.
    private void OnChanged(ChangeNotice notice)
    {
        if (!notice.IsAny(DataChange.Plan, DataChange.Plots, DataChange.Pools, DataChange.Rates)) return;

        InvokeFromOutside(async () =>
        {
            await LoadAsync();

            // A year that is not drawn now is out of date: it is read again when it is asked for.
            if (IsYear)
            {
                await LoadYearAsync();
            }
            else
            {
                _yearAsked = null;
            }

            StateHasChanged();
        });
    }
}