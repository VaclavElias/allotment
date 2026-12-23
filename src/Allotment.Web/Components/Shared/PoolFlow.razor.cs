using System.Globalization;
using Allotment.Domain.Planning;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Where a pool's money goes in a month or in a year, as a drawing on its page. The page loads the projection
/// of the months ahead and hands it over, in the pool's currency or in the one the page shows it in, and a
/// year is asked for here, in the same currency, since it can start before them. The
/// names of what comes in and of the plots of other pools come from the lines and the rules, which are loaded
/// here and again whenever <see cref="ChangeNotifier"/> says the plan or a plot changed.
/// </summary>
public partial class PoolFlow(PlannedLineService lineService, AllotmentRuleService ruleService, PoolService poolService, ProjectionService projectionService, ChangeNotifier changes) : CancellableComponent
{
    // The pool's bar is this high, in pixels, and every band is drawn to its scale.
    private const double BarHeight = 240;

    // A name with its amount under it needs this much, however thin its band is.
    private const double RowHeight = 38;

    private const double RowGap = 6;

    // The thinnest a band's own bar is drawn, so the smallest amount is still seen.
    private const double LeastHeight = 2;

    private List<PlannedLine>? _lines;
    private List<AllotmentRule>? _rules;
    private HashSet<int> _visiblePools = [];
    private int _loadedPoolId;
    private int _shown;

    // A year is added up in the place of a month: which one, its months as far as the plan covers them, and
    // the projection they were worked out beside, so a new one from the page brings them anew.
    private bool _isYear;
    private int _year;
    private IReadOnlyList<PoolMonth> _yearMonths = [];
    private PoolProjection? _yearIsOf;

    [Parameter, EditorRequired]
    public required PoolProjection Projection { get; set; }

    private Pool Pool => Projection.Pool;

    private Month Now => projectionService.CurrentMonth;

    // The months the drawing adds up: the one shown, or those of the year shown.
    private IReadOnlyList<PoolMonth> Period => _isYear ? _yearMonths : [Projection.Months[_shown]];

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
    // each pool and after that when the notifier says so. Fewer months can leave the month shown behind.
    protected override async Task OnParametersSetAsync()
    {
        _shown = Math.Clamp(_shown, 0, Math.Max(0, Projection.Months.Count - 1));

        if (_loadedPoolId != Pool.Id)
        {
            _loadedPoolId = Pool.Id;
            await LoadAsync();
        }

        if (_isYear && !ReferenceEquals(_yearIsOf, Projection))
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

        _yearIsOf = Projection;
        _yearMonths = first > december ? [] : (await projectionService.GetPoolAsync(Pool.Id, first.MonthsUntil(december) + 1, first, DisposalToken))?.In(Projection.Currency).Months ?? [];
    }

    // A year starts as the year of the month that was shown.
    private async Task SetPeriodAsync(ChangeEventArgs change)
    {
        _isYear = change.Value?.ToString() == "year";

        if (!_isYear) return;

        _year = Math.Clamp(Projection.Months[_shown].Month.Year, FirstYear, LastYear);
        await LoadYearAsync();
    }

    private bool CanStep(int by) => _isYear
        ? _year + by >= FirstYear && _year + by <= LastYear
        : _shown + by >= 0 && _shown + by < Projection.Months.Count;

    private async Task StepAsync(int by)
    {
        if (!CanStep(by)) return;

        if (_isYear)
        {
            _year += by;
            await LoadYearAsync();
        }
        else
        {
            _shown += by;
        }
    }

    private async Task GoToNowAsync()
    {
        if (!CanGoToNow) return;

        if (_isYear)
        {
            _year = Now.Year;
            await LoadYearAsync();
        }
        else
        {
            _shown = IndexOfNow;
        }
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
    // give to plots of this one, each leading to its own drawing where the user sees that pool, and, when the
    // plan allots more than comes in, what is taken from the remainder. An income that was changed from a
    // date is two lines of one name, and one band.
    private List<Band> ComesIn(IReadOnlyList<PoolMonth> months)
    {
        var bands = new List<Band>();

        foreach (var named in months.SelectMany(month => month.Sums.Incomes).GroupBy(fallen => _lines?.Find(line => line.Id == fallen.LineId)?.Name ?? "Income"))
        {
            bands.Add(new Band($"line-{named.Key}", named.Key, named.Sum(fallen => fallen.Amount), Pool.Colour, Address: $"pools/{Pool.Id}?tab=lines"));
        }

        foreach (var given in GivenByOthers(months).GroupBy(allotment => allotment.FromPoolId))
        {
            var from = _rules?.Find(rule => rule.PoolId == given.Key)?.Pool;
            Money? taken = from is null || from.Currency == Pool.Currency || Projection.IsConverted ? null : new Money(given.Sum(allotment => allotment.Taken), from.Currency);

            bands.Add(new Band($"pool-{given.Key}", $"From {from?.Name ?? "another pool"}", given.Sum(allotment => allotment.Given), from?.Colour, IconName.Folder, _visiblePools.Contains(given.Key) ? $"pools/{given.Key}?tab=flow{ShownIn('&')}" : null, taken));
        }

        var income = months.Sum(month => month.Sums.Income);
        var allotted = months.Sum(month => month.Sums.Allotted);

        if (allotted > income)
        {
            bands.Add(new Band("remainder", "From what was not allotted", allotted - income, null, IsPlain: true));
        }

        bands.RemoveAll(band => band.Amount <= 0);

        return bands;
    }

    // Where it goes: each plot of the pool with what it was given, by this pool and by others, the plots of
    // other pools this one gives to, and what no allotment took. A plot leads to its page, one of another
    // pool where the user sees that pool.
    private List<Band> GoesTo(IReadOnlyList<PoolMonth> months)
    {
        var bands = new List<Band>();

        foreach (var plot in Pool.Plots)
        {
            bands.Add(new Band($"plot-{plot.Id}", plot.Name, months.Sum(month => month.Of(plot.Id)?.Received ?? 0), plot.Colour, IconName.Leaf, $"plots/{plot.Id}"));
        }

        foreach (var taken in months.SelectMany(month => month.Sums.Allotments).Where(allotment => !Pool.Plots.Exists(plot => plot.Id == allotment.PlotId)).GroupBy(allotment => allotment.PlotId))
        {
            var plot = _rules?.Find(rule => rule.PlotId == taken.Key)?.Plot;
            var to = plot?.Pool;
            var name = plot is null ? "A plot of another pool" : to is null ? plot.Name : $"{to.Name}: {plot.Name}";
            Money? given = to is null || to.Currency == Pool.Currency || Projection.IsConverted ? null : new Money(taken.Sum(allotment => allotment.Given), to.Currency);

            bands.Add(new Band($"plot-{taken.Key}", name, taken.Sum(allotment => allotment.Taken), plot?.Colour, IconName.Leaf, to is not null && _visiblePools.Contains(to.Id) ? $"plots/{taken.Key}" : null, given));
        }

        var income = months.Sum(month => month.Sums.Income);
        var allotted = months.Sum(month => month.Sums.Allotted);

        if (income > allotted)
        {
            bands.Add(new Band("remainder", "Not allotted", income - allotted, null, IsPlain: true));
        }

        bands.RemoveAll(band => band.Amount <= 0);

        return bands;
    }

    // What other pools gave to plots of this one in the months.
    private IEnumerable<ProjectedAllotment> GivenByOthers(IReadOnlyList<PoolMonth> months) =>
        months.SelectMany(month => month.Sums.Plots).SelectMany(plot => plot.Allotments).Where(allotment => allotment.FromPoolId != Pool.Id);

    // The bands of the months with their places; null when nothing moves in them.
    private Drawing? Draw(IReadOnlyList<PoolMonth> months)
    {
        var comesIn = ComesIn(months);
        var goesTo = GoesTo(months);
        var total = (double)Math.Max(comesIn.Sum(band => band.Amount), goesTo.Sum(band => band.Amount));

        if (total <= 0) return null;

        var scale = BarHeight / total;
        var height = Math.Max(BarHeight, Math.Max(HeightOf(comesIn, scale), HeightOf(goesTo, scale)));
        var barTop = (height - BarHeight) / 2;

        return new Drawing(height, barTop, Place(comesIn, scale, height, barTop), Place(goesTo, scale, height, barTop));
    }

    private static double BarOf(Band band, double scale) => Math.Max((double)band.Amount * scale, LeastHeight);

    // A column of bands, each in a row that has room for its name.
    private static double HeightOf(List<Band> bands, double scale) => bands.Sum(band => Math.Max(BarOf(band, scale), RowHeight)) + RowGap * Math.Max(0, bands.Count - 1);

    // The bands of one side from the top down, the column in the middle of the drawing's height, and their
    // ends at the pool's bar one after another with no gap.
    private static List<PlacedBand> Place(List<Band> bands, double scale, double height, double barTop)
    {
        var placed = new List<PlacedBand>(bands.Count);
        var rowTop = (height - HeightOf(bands, scale)) / 2;
        var along = barTop;

        foreach (var band in bands)
        {
            var bar = BarOf(band, scale);
            var row = Math.Max(bar, RowHeight);
            var share = (double)band.Amount * scale;

            placed.Add(new PlacedBand(band, rowTop + (row - bar) / 2, bar, along, along + Math.Max(share, 1)));

            rowTop += row + RowGap;
            along += share;
        }

        return placed;
    }

    // The band between its own bar, at one edge of the drawing, and its part of the pool's bar in the middle.
    private static string Ribbon(PlacedBand placed, int edge, int middle)
    {
        var bend = Number((edge + middle) / 2d);
        var (top, bottom) = (Number(placed.Top), Number(placed.Top + placed.Height));
        var (barTop, barBottom) = (Number(placed.BarTop), Number(placed.BarBottom));

        return $"M{edge} {top} C{bend} {top} {bend} {barTop} {middle} {barTop} L{middle} {barBottom} C{bend} {barBottom} {bend} {bottom} {edge} {bottom} Z";
    }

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

    // A band's amount, in the currency that is shown, and after it in brackets the same money in another
    // pool's; where everything was converted into one currency there is no other.
    private string AmountText(Band band)
    {
        var amount = new Money(band.Amount, Projection.Currency).AmountText;

        return band.Other is { } other ? $"{amount} ({other})" : amount;
    }

    // A band has the colour a user gave to what it stands for, and the interface's own when there is none;
    // what is not allotted has no colour, which keeps it apart from everything that has a purpose.
    private static string? ThemeOf(Band band) => band.IsPlain ? null : band.Colour?.ThemeClass() ?? "theme-primary";

    // A number for the drawing: the browser reads a point as the decimal sign, whatever the server's language.
    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // Something the money comes from or goes to, with its amount in the pool's currency.
    private sealed record Band(string Key, string Name, decimal Amount, Colour? Colour, IconName? Icon = null, string? Address = null, Money? Other = null, bool IsPlain = false);

    // A band with its own bar, from its top down, and its part of the pool's bar.
    private sealed record PlacedBand(Band Band, double Top, double Height, double BarTop, double BarBottom)
    {
        public double Middle => Top + Height / 2;
    }

    private sealed record Drawing(double Height, double BarTop, List<PlacedBand> ComesIn, List<PlacedBand> GoesTo)
    {
        public bool HasOtherCurrency => ComesIn.Exists(placed => placed.Band.Other is not null) || GoesTo.Exists(placed => placed.Band.Other is not null);
    }
}