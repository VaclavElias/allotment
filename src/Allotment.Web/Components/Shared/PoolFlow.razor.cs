using System.Globalization;
using Allotment.Domain.Planning;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Where the plan says a pool's money goes in a month or in a year, on its page: the bands of a
/// <see cref="FlowDrawing"/>. The page loads the projection of the months ahead and hands it over, in the
/// pool's currency or in the one the page shows it in, and a year is asked for here, in the same currency,
/// since it can start before them. Which month or year is drawn is the page's to say, from its address, and
/// the arrows ask the page for another. The names of what comes in and of the plots of other pools come from the
/// lines and the rules, which are loaded here and again whenever <see cref="ChangeNotifier"/> says the plan or
/// a plot changed.
/// </summary>
public partial class PoolFlow(PlannedLineService lineService, AllotmentRuleService ruleService, PoolService poolService, ProjectionService projectionService, ChangeNotifier changes) : CancellableComponent
{
    private List<PlannedLine>? _lines;
    private List<AllotmentRule>? _rules;
    private HashSet<int> _visiblePools = [];
    private int _loadedPoolId;
    private int _shown;

    // A year is added up in the place of a month: which one, its months as far as the plan covers them, and
    // the year and the projection they were worked out for, so another of either brings them anew.
    private bool _isYear;
    private int _year;
    private IReadOnlyList<PoolMonth> _yearMonths = [];
    private int _yearLoaded;
    private PoolProjection? _yearIsOf;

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

    private Pool Pool => Projection.Pool;

    private Month Now => projectionService.CurrentMonth;

    // The months the drawing adds up: the one shown, or those of the year shown.
    private IReadOnlyList<PoolMonth> MonthsShown => _isYear ? _yearMonths : [Projection.Months[_shown]];

    // What is drawn, as an address says it: another pool's drawing is asked for the same.
    private Period PeriodShown => _isYear ? Domain.Period.OfYear(_year) : Domain.Period.Of(Projection.Months[_shown].Month);

    private int LastIndex => Math.Max(0, Projection.Months.Count - 1);

    // A year can be shown from the one the plan starts in, as far ahead as the months can be asked for.
    private int FirstYear => Pool.StartsOn.Year;

    private int LastYear => Math.Max(FirstYear, Now.Year + ProjectionService.MaxMonths / 12 - 1);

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

        if (_isYear && (_yearLoaded != _year || !ReferenceEquals(_yearIsOf, Projection)))
        {
            await LoadYearAsync();
        }
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    private async Task LoadAsync()
    {
        _lines = await lineService.GetPoolLinesAsync(Pool.Id, DisposalToken);
        _rules = await ruleService.GetPoolRulesAsync(Pool.Id, DisposalToken);
        _visiblePools = [.. (await poolService.GetPoolsAsync(DisposalToken)).Select(pool => pool.Id)];
    }

    // The months of the year shown, from January or from where the plan starts when that is later.
    private async Task LoadYearAsync()
    {
        var january = new Month(_year, 1);
        var december = new Month(_year, 12);
        var first = Pool.StartsOn > january ? Pool.StartsOn : january;

        _yearLoaded = _year;
        _yearIsOf = Projection;
        _yearMonths = first > december ? [] : (await projectionService.GetPoolAsync(Pool.Id, first.MonthsUntil(december) + 1, first, DisposalToken))?.In(Projection.Currency).Months ?? [];
    }

    // Where a month stands among the months ahead, or the nearest of them where it is not one.
    private int IndexOf(Month month) => Projection.Months.Count == 0 ? 0 : Math.Clamp(Projection.Months[0].Month.MonthsUntil(month), 0, LastIndex);

    // A year starts as the year of the month that was shown, and a month as the first of the year's among
    // the months ahead.
    private Task SetPeriodAsync(bool isYear) => OnPeriod.InvokeAsync(isYear
        ? Domain.Period.OfYear(Math.Clamp(Projection.Months[_shown].Month.Year, FirstYear, LastYear))
        : Domain.Period.Of(Projection.Months[IndexOf(new Month(_year, 1))].Month));

    private bool CanStep(int by) => _isYear
        ? _year + by >= FirstYear && _year + by <= LastYear
        : _shown + by >= 0 && _shown + by < Projection.Months.Count;

    private async Task StepAsync(int by)
    {
        if (!CanStep(by)) return;

        await OnPeriod.InvokeAsync(_isYear ? Domain.Period.OfYear(_year + by) : Domain.Period.Of(Projection.Months[_shown + by].Month));
    }

    private async Task GoToNowAsync()
    {
        if (!CanGoToNow) return;

        await OnPeriod.InvokeAsync(_isYear ? Domain.Period.OfYear(Now.Year) : Domain.Period.Of(Now));
    }

    // A line, a rule or a plot changed: the event comes from that code, so go back through the renderer.
    private void OnChanged(DataChange change)
    {
        if (change is not (DataChange.Plan or DataChange.Plots or DataChange.Pools)) return;

        _ = InvokeAsync(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }

    // What comes into the pool in the months: each income, which leads to the pool's lines, what other pools
    // give to plots of this one, each leading to its own drawing of the same month or year where the user
    // sees that pool, and, when the
    // plan allots more than comes in, what is taken from the remainder. An income that was changed from a
    // date is two lines of one name, and one band.
    private List<FlowBand> ComesIn(IReadOnlyList<PoolMonth> months)
    {
        var bands = new List<FlowBand>();

        foreach (var named in months.SelectMany(month => month.Sums.Incomes).GroupBy(fallen => _lines?.Find(line => line.Id == fallen.LineId)?.Name ?? "Income"))
        {
            bands.Add(new FlowBand($"line-{named.Key}", named.Key, named.Sum(fallen => fallen.Amount), Pool.Colour, Address: $"pools/{Pool.Id}?tab=lines"));
        }

        foreach (var given in GivenByOthers(months).GroupBy(allotment => allotment.FromPoolId))
        {
            var from = _rules?.Find(rule => rule.PoolId == given.Key)?.Pool;
            Money? taken = from is null || from.Currency == Pool.Currency || Projection.IsConverted ? null : new Money(given.Sum(allotment => allotment.Taken), from.Currency);

            bands.Add(new FlowBand($"pool-{given.Key}", $"From {from?.Name ?? "another pool"}", given.Sum(allotment => allotment.Given), from?.Colour, IconName.Folder, _visiblePools.Contains(given.Key) ? $"pools/{given.Key}?tab=flow&of={PeriodShown}{ShownIn('&')}" : null, taken));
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
    // other pools this one gives to, and what no allotment took. A plot leads to its page, one of another
    // pool where the user sees that pool.
    private List<FlowBand> GoesTo(IReadOnlyList<PoolMonth> months)
    {
        var bands = new List<FlowBand>();

        foreach (var plot in Pool.Plots)
        {
            bands.Add(new FlowBand($"plot-{plot.Id}", plot.Name, months.Sum(month => month.Of(plot.Id)?.Received ?? 0), plot.Colour, IconName.Leaf, $"plots/{plot.Id}"));
        }

        foreach (var taken in months.SelectMany(month => month.Sums.Allotments).Where(allotment => !Pool.Plots.Exists(plot => plot.Id == allotment.PlotId)).GroupBy(allotment => allotment.PlotId))
        {
            var plot = _rules?.Find(rule => rule.PlotId == taken.Key)?.Plot;
            var to = plot?.Pool;
            var name = plot is null ? "A plot of another pool" : to is null ? plot.Name : $"{to.Name}: {plot.Name}";
            Money? given = to is null || to.Currency == Pool.Currency || Projection.IsConverted ? null : new Money(taken.Sum(allotment => allotment.Given), to.Currency);

            bands.Add(new FlowBand($"plot-{taken.Key}", name, taken.Sum(allotment => allotment.Taken), plot?.Colour, IconName.Leaf, to is not null && _visiblePools.Contains(to.Id) ? $"plots/{taken.Key}" : null, given));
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
    private IEnumerable<ProjectedAllotment> GivenByOthers(IReadOnlyList<PoolMonth> months) =>
        months.SelectMany(month => month.Sums.Plots).SelectMany(plot => plot.Allotments).Where(allotment => allotment.FromPoolId != Pool.Id);

    // The sums of the months in words, which is the drawing for whoever does not see it. A year that the plan
    // covers in part says which of its months these are.
    private string Summary(IReadOnlyList<PoolMonth> months)
    {
        if (months.Count == 0) return $"The plan has no month in {Number(_year)}.";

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