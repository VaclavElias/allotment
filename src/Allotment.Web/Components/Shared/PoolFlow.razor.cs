using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Where the plan says a pool's money goes in a month or in a year, on its page: the bands of a
/// <see cref="FlowDrawing"/>. The page loads the projection of the months ahead and hands it over, in the
/// pool's currency or in the one the page shows it in, and a year is asked for here, in the same currency,
/// since it can start before them. Which month or year is drawn is the page's to say, from its address, and
/// the arrows ask the page for another. The names of what comes in and of the plots of other pools come from the
/// lines and the rules, which are loaded here and again, with the year, whenever <see cref="ChangeNotifier"/>
/// says the plan, a plot, a pool or a rate changed, here or in another window.
/// </summary>
public partial class PoolFlow(PlannedLineService lineService, AllotmentRuleService ruleService, ProjectionQueries projectionQueries, ChangeNotifier changes, Today today) : CancellableComponent
{
    private readonly LatestRequest _loads = new();
    private readonly LatestRequest _yearLoads = new();
    private List<LineSummary>? _lines;
    private List<RuleSummary>? _rules;
    private int _loadedPoolId;
    private int _shown;

    // A year is added up in the place of a month: the one that is asked for, and the months of the one that
    // is drawn, as far as the plan covers them. What a year's months depend on besides the plan is the
    // year, the currency and the month the plan starts in: what was asked for last, and what the months
    // that are drawn are of, so the year's name and its sums change together (D58).
    private bool _isYear;
    private int _year;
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

    private Month Now => today.Month;

    // The months the drawing adds up: the one shown, or those of the year shown.
    private IReadOnlyList<Monthly<ProjectedPool>> MonthsShown => _isYear ? _yearMonths : [Projection.Months[_shown]];

    // The year whose months are drawn, which the year asked for is ahead of while its months are read.
    private int YearDrawn => _yearIsOf?.Year ?? _year;

    // What is drawn, as an address says it: another pool's drawing is asked for the same.
    private Period PeriodShown => _isYear ? Core.Period.OfYear(_year) : Core.Period.Of(Projection.Months[_shown].Month);

    private int LastIndex => Math.Max(0, Projection.Months.Count - 1);

    // A year can be shown from the one the plan starts in, as far ahead as the months can be asked for.
    private int FirstYear => Pool.StartsOn.Year;

    private int LastYear => Math.Max(FirstYear, Now.Year + ProjectionQueries.MaxMonths / 12 - 1);

    // Where "This month" leads among the months ahead; below zero when the plan starts later.
    private int IndexOfNow
    {
        get
        {
            for (var index = 0; index < Projection.Months.Count; index++)
            {
                if (Projection.Months[index].Month == Now) return index;
            }

            return -1;
        }
    }

    private bool CanGoToNow => _isYear ? FirstYear <= Now.Year : IndexOfNow >= 0;

    private bool IsAtNow => _isYear ? _year == Now.Year : _shown == IndexOfNow;

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // The page hands over a projection worked out anew after every change, so the names are loaded once for
    // each pool and after that when the notifier says so. What is asked for is drawn as near as the plan has
    // it: a year from the one the plan starts in, and a month among the months ahead.
    protected override async Task OnParametersSetAsync()
    {
        _isYear = Period is { IsYear: true };

        if (Period is not { } period)
        {
            _shown = 0;
        }
        else if (period.IsYear)
        {
            _year = Math.Clamp(period.Year, FirstYear, LastYear);
            _shown = Math.Min(_shown, LastIndex);
        }
        else
        {
            _shown = IndexOf(period.First);
        }

        if (_loadedPoolId != Pool.Id)
        {
            _loadedPoolId = Pool.Id;
            await LoadAsync();
        }

        if (_isYear && _yearAsked != (_year, Projection.Currency, Pool.StartsOn))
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
        var asked = (Year: _year, Projection.Currency, Pool.StartsOn);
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

    // Where a month stands among the months ahead, or the nearest of them where it is not one.
    private int IndexOf(Month month) => Projection.Months.Count == 0 ? 0 : Math.Clamp(Projection.Months[0].Month.MonthsUntil(month), 0, LastIndex);

    // A year starts as the year of the month that was shown, and a month as the first of the year's among
    // the months ahead.
    private Task SetPeriodAsync(bool isYear) => OnPeriod.InvokeAsync(isYear
        ? Core.Period.OfYear(Math.Clamp(Projection.Months[_shown].Month.Year, FirstYear, LastYear))
        : Core.Period.Of(Projection.Months[IndexOf(new Month(_year, 1))].Month));

    private bool CanStep(int by) => _isYear
        ? _year + by >= FirstYear && _year + by <= LastYear
        : _shown + by >= 0 && _shown + by < Projection.Months.Count;

    private async Task StepAsync(int by)
    {
        if (!CanStep(by)) return;

        await OnPeriod.InvokeAsync(_isYear ? Core.Period.OfYear(_year + by) : Core.Period.Of(Projection.Months[_shown + by].Month));
    }

    private async Task GoToNowAsync()
    {
        if (!CanGoToNow) return;

        await OnPeriod.InvokeAsync(_isYear ? Core.Period.OfYear(Now.Year) : Core.Period.Of(Now));
    }

    // A line, a rule, a plot, a pool or a rate changed: the event comes from that code, so go back through
    // the renderer. The months ahead come from the page, which hears the same; a year's are read here.
    private void OnChanged(ChangeNotice notice)
    {
        if (!notice.IsAny(DataChange.Plan, DataChange.Plots, DataChange.Pools, DataChange.Rates)) return;

        _ = InvokeAsync(async () =>
        {
            await LoadAsync();

            if (_isYear)
            {
                await LoadYearAsync();
            }

            StateHasChanged();
        });
    }

    // What comes into the pool in the months: each income, which leads to the pool's lines, what other pools
    // give to plots of this one, each leading to its own drawing of the same month or year, and, when the
    // plan allots more than comes in, what is taken from the remainder. An income that was changed from a
    // date is two lines of one name, and one band. The pools the user has no access to are one band with no
    // name, which leads nowhere and says only what arrives (D66).
    private List<FlowBand> ComesIn(IReadOnlyList<Monthly<ProjectedPool>> months)
    {
        var bands = new List<FlowBand>();

        foreach (var named in months.SelectMany(month => month.Sums.Incomes).GroupBy(fallen => _lines?.Find(line => line.Id == fallen.LineId)?.Name ?? "Income"))
        {
            bands.Add(new FlowBand($"line-{named.Key}", named.Key, named.Sum(fallen => fallen.Amount), Pool.Colour, Address: $"pools/{Pool.Id}?tab=lines"));
        }

        foreach (var given in GivenByOthers(months).GroupBy(allotment => allotment.FromPoolId))
        {
            var from = given.Key is { } fromId ? Projection.OtherPools.FirstOrDefault(other => other.Id == fromId) : null;
            Money? taken = from is null || from.Currency == Pool.Currency || Projection.IsConverted ? null : new Money(given.Sum(allotment => allotment.Taken), from.Currency);

            bands.Add(new FlowBand($"pool-{from?.Id}", $"From {from?.Name ?? "another pool"}", given.Sum(allotment => allotment.Given), from?.Colour, IconName.Folder, from is null ? null : $"pools/{from.Id}?tab=flow&of={PeriodShown}{ShownIn('&')}", taken));
        }

        var income = months.Sum(month => month.Sums.Income);
        var allotted = months.Sum(month => month.Sums.Allotted);

        if (allotted > income)
        {
            bands.Add(new FlowBand("remainder", "From what was not allotted", allotted - income, null, IsPlain: true));
        }

        bands.RemoveAll(band => band.Amount <= 0);

        return bands;
    }

    // Where it goes: each plot of the pool with what it was given, by this pool and by others, the plots of
    // other pools this one gives to, and what no allotment took. A plot leads to its page. The plots of the
    // pools the user has no access to are one band with no name, which says only what leaves (D66).
    private List<FlowBand> GoesTo(IReadOnlyList<Monthly<ProjectedPool>> months)
    {
        var bands = new List<FlowBand>();

        foreach (var plot in Pool.Plots)
        {
            bands.Add(new FlowBand($"plot-{plot.Id}", plot.Name, months.Sum(month => month.Sums.Of(plot.Id)?.Received ?? 0), plot.Colour, IconName.Leaf, $"plots/{plot.Id}"));
        }

        foreach (var taken in months.SelectMany(month => month.Sums.Allotments).Where(allotment => allotment.ToPoolId != Pool.Id).GroupBy(allotment => allotment.PlotId))
        {
            var rule = taken.Key is { } plotId ? _rules?.Find(rule => rule.Plot?.Id == plotId) : null;
            var plot = rule?.Plot;
            var to = rule?.To;
            Money? given = to is null || to.Currency == Pool.Currency || Projection.IsConverted ? null : new Money(taken.Sum(allotment => allotment.Given), to.Currency);

            bands.Add(new FlowBand($"plot-{taken.Key}", plot?.NameIn(Pool.Id) ?? "A plot of another pool", taken.Sum(allotment => allotment.Taken), plot?.Colour, IconName.Leaf, plot is null ? null : $"plots/{plot.Id}", given));
        }

        var income = months.Sum(month => month.Sums.Income);
        var allotted = months.Sum(month => month.Sums.Allotted);

        if (income > allotted)
        {
            bands.Add(new FlowBand("remainder", "Not allotted", income - allotted, null, IsPlain: true));
        }

        bands.RemoveAll(band => band.Amount <= 0);

        return bands;
    }

    // What other pools gave to plots of this one in the months.
    private IEnumerable<ProjectedAllotment> GivenByOthers(IReadOnlyList<Monthly<ProjectedPool>> months) =>
        months.SelectMany(month => month.Sums.Plots).SelectMany(plot => plot.Allotments).Where(allotment => allotment.FromPoolId != Pool.Id);

    // The sums of the months in words, which is the drawing for whoever does not see it. A year that the plan
    // covers in part says which of its months these are.
    private string Summary(IReadOnlyList<Monthly<ProjectedPool>> months)
    {
        if (months.Count == 0) return $"The plan has no month in {Number(YearDrawn)}.";

        var income = months.Sum(month => month.Sums.Income);
        var allotted = months.Sum(month => month.Sums.Allotted);
        var fromOthers = GivenByOthers(months).Sum(allotment => allotment.Given);
        var parts = new List<string> { $"{Text(income)} comes in" };

        if (fromOthers > 0)
        {
            parts.Add($"other pools give {Text(fromOthers)}");
        }

        parts.Add($"the pool allots {Text(allotted)}");

        var last = income >= allotted
            ? $"{Text(income - allotted)} of the {(_isYear ? "year" : "month")} is not allotted"
            : $"{Text(allotted - income)} is taken from what was not allotted";

        var sums = $"{string.Join(", ", parts)} and {last}.";

        if (!_isYear || months.Count == 12) return sums;

        return months.Count == 1 ? $"{months[0].Month.Name} alone: {sums}" : $"{months[0].Month.Name} to {months[^1].Month.Name}: {sums}";
    }

    private string Text(decimal amount) => new Money(amount, Projection.Currency).ToString();

    // What an address takes so that the page it leads to is shown in the same currency: nothing for the pool's own.
    private string ShownIn(char separator) => Projection.IsConverted ? $"{separator}in={Projection.Currency}" : "";

    // A number for the drawing: the browser reads a point as the decimal sign, whatever the server's language.
    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}