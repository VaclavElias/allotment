using System.Globalization;
using Allotment.Domain.Records;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Where the records say a pool's money really went in a month or in a year, on its page: the bands of a
/// <see cref="FlowDrawing"/>. <see cref="RecordedService"/> adds the records up, in the pool's currency or in
/// the one the page shows, and is asked again whenever <see cref="ChangeNotifier"/> says a record changed, or
/// the plan, a plot or a rate, since the sums name the lines and the plots and convert with the rates.
/// </summary>
public partial class PoolRealFlow(RecordedService recordedService, ChangeNotifier changes, TimeProvider timeProvider) : CancellableComponent
{
    private PoolRecorded? _recorded;
    private bool _isPlaced;
    private string? _loadedIn;
    private bool _isYear;
    private Month _month;
    private int _year;

    [Parameter, EditorRequired]
    public required Pool Pool { get; set; }

    /// <summary>
    /// The currency the page shows the drawing in; the pool's own when it says none.
    /// </summary>
    [Parameter]
    public string? Currency { get; set; }

    private Month Now => Month.Of(DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime));

    // The months that can be shown run from the first record to this month, or to the last record where
    // one is dated later.
    private Month First => _recorded?.First ?? Now;

    private Month Last => _recorded?.Last is { } last && last > Now ? last : Now;

    private bool IsAtNow => _isYear ? _year == Now.Year : _month == Now;

    private string Span => _isYear ? "year" : "month";

    // The year that is not over yet is a year to date.
    private string Label => !_isYear ? _month.Name : _year == Now.Year ? $"{Number(_year)} so far" : Number(_year);

    private string RecordsAddress => $"pools/{Pool.Id}?tab=records";

    // What is said where an account keeps another currency than the drawing's: the rate, and that it is today's.
    private string? ConvertedText => _recorded is { ConvertedFrom.Count: > 0 } recorded
        ? $" The records of an account in {string.Join(" or ", recorded.ConvertedFrom)} are converted at the rate in use today, not at the rate of their day: {RateText.Of(recorded.Rates, recorded.ConvertedFrom, recorded.Currency)}."
        : null;

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // A pool whose records stop before this month starts at the last month that has any.
    protected override async Task OnParametersSetAsync()
    {
        if (_isPlaced && _loadedIn == Currency) return;

        _loadedIn = Currency;

        if (_isPlaced)
        {
            await LoadAsync();

            return;
        }

        _isPlaced = true;
        _month = Now;
        await LoadAsync();

        if (_recorded?.Last is { } last && last < Now)
        {
            _month = last;
            await LoadAsync();
        }
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    private async Task LoadAsync()
    {
        var (first, last) = _isYear ? (new Month(_year, 1), new Month(_year, 12)) : (_month, _month);

        _recorded = await recordedService.GetPoolAsync(Pool.Id, first, last, Currency, DisposalToken);
    }

    // A year starts as the year of the month that was shown, and a month as the last of the year's that can be.
    private async Task SetPeriodAsync(bool isYear)
    {
        _isYear = isYear;

        if (_isYear)
        {
            _year = _month.Year;
        }
        else if (_month.Year != _year)
        {
            var december = new Month(_year, 12);

            _month = december > Last ? Last : december < First ? First : december;
        }

        await LoadAsync();
    }

    private bool CanStep(int by) => _isYear
        ? _year + by >= First.Year && _year + by <= Last.Year
        : _month.AddMonths(by) >= First && _month.AddMonths(by) <= Last;

    private async Task StepAsync(int by)
    {
        if (!CanStep(by)) return;

        if (_isYear)
        {
            _year += by;
        }
        else
        {
            _month = _month.AddMonths(by);
        }

        await LoadAsync();
    }

    private async Task GoToNowAsync()
    {
        _year = Now.Year;
        _month = Now;
        await LoadAsync();
    }

    // A record, a line, a plot or a rate changed: the event comes from that code, so go back through the renderer.
    private void OnChanged(DataChange change)
    {
        _ = InvokeAsync(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }

    // What came in, on the left: each planned income, which leads to the pool's lines, the income no line
    // expected, what a plot got back beyond what went out of it, the money in nobody explained, and what
    // transfers brought. Where it went, on the right: each plot, the pool's own first and in their order, a
    // commitment that goes out of no plot, the money out nobody explained, and what transfers took. The two
    // sides differ by what the accounts hold more or less, which is the last band of the smaller side.
    private (List<FlowBand> ComesIn, List<FlowBand> GoesTo) Bands(RecordedSums sums)
    {
        var comesIn = new List<FlowBand>();
        var goesTo = new List<FlowBand>();

        foreach (var named in sums.Incomes.GroupBy(income => _recorded?.LineNames.GetValueOrDefault(income.Id) ?? "Income"))
        {
            comesIn.Add(new FlowBand($"line-{named.Key}", named.Key, named.Sum(income => income.Amount), Pool.Colour, Address: $"pools/{Pool.Id}?tab=lines"));
        }

        comesIn.Add(new FlowBand("other-income", "Other income", sums.OtherIncome, Pool.Colour, Address: RecordsAddress));
        comesIn.AddRange(PlotBands(sums.Plots.Where(plot => plot.Amount < 0).Select(plot => plot with { Amount = -plot.Amount }), "Back into "));
        comesIn.Add(new FlowBand("unexplained", "Not explained", sums.UnexplainedIn, null, Address: RecordsAddress, Theme: "theme-warning"));
        comesIn.Add(new FlowBand("transfers", "From other accounts", sums.Moved, null, IsPlain: true));

        goesTo.AddRange(PlotBands(sums.Plots.Where(plot => plot.Amount > 0), ""));
        goesTo.Add(new FlowBand("no-plot", "Commitments with no plot", sums.NoPlot, Pool.Colour, Address: $"pools/{Pool.Id}?tab=lines"));
        goesTo.Add(new FlowBand("unexplained", "Not explained", sums.UnexplainedOut, null, Address: RecordsAddress, Theme: "theme-warning"));
        goesTo.Add(new FlowBand("transfers", "To other accounts", -sums.Moved, null, IsPlain: true));

        comesIn.RemoveAll(band => band.Amount <= 0);
        goesTo.RemoveAll(band => band.Amount <= 0);

        var kept = comesIn.Sum(band => band.Amount) - goesTo.Sum(band => band.Amount);

        if (kept > 0)
        {
            goesTo.Add(new FlowBand("kept", "Stayed in the accounts", kept, null, IsPlain: true));
        }
        else if (kept < 0)
        {
            comesIn.Add(new FlowBand("kept", "From what the accounts held", -kept, null, IsPlain: true));
        }

        return (comesIn, goesTo);
    }

    // A band for each plot: the pool's own in the pool's order, then those of other pools under their pool's
    // name, and as one band the plots of pools the user has no access to, which have no name here.
    private List<FlowBand> PlotBands(IEnumerable<RecordedAmount> amounts, string prefix)
    {
        var bands = new List<FlowBand>();
        var hidden = 0m;

        foreach (var amount in amounts.OrderBy(amount => Pool.Plots.FindIndex(plot => plot.Id == amount.Id) is var index && index < 0 ? int.MaxValue : index).ThenBy(amount => amount.Id))
        {
            var plot = Pool.Plots.Find(own => own.Id == amount.Id) ?? _recorded?.Plots.FirstOrDefault(named => named.Id == amount.Id);

            if (plot is null)
            {
                hidden += amount.Amount;
            }
            else
            {
                var name = plot.PoolId == Pool.Id || plot.Pool is null ? plot.Name : $"{plot.Pool.Name}: {plot.Name}";

                bands.Add(new FlowBand($"plot-{plot.Id}", prefix + name, amount.Amount, plot.Colour, IconName.Leaf, $"plots/{plot.Id}"));
            }
        }

        bands.Add(new FlowBand("plot-hidden", $"{prefix}{(prefix.Length == 0 ? "A" : "a")} plot of another pool", hidden, null, IconName.Leaf));

        return bands;
    }

    // The sums in words, which is the drawing for whoever does not see it.
    private string Summary(RecordedSums sums)
    {
        if (sums.Records == 0) return $"There is no record in {(_isYear ? Number(_year) : _month.Name)}.";

        var cameIn = sums.CameIn > 0 ? $"{Text(sums.CameIn)} came in" : "Nothing came in";
        var wentOut = sums.WentOut > 0 ? $"{Text(sums.WentOut)} went out" : "nothing went out";
        var parts = new List<string> { $"{cameIn} and {wentOut}, by {Plural.Of(sums.Records, "record", "records")}." };

        if (sums.Moved > 0)
        {
            parts.Add($"Transfers brought {Text(sums.Moved)} from other accounts.");
        }
        else if (sums.Moved < 0)
        {
            parts.Add($"Transfers took {Text(-sums.Moved)} to other accounts.");
        }

        if (sums.Change != 0)
        {
            parts.Add($"The accounts hold {Text(Math.Abs(sums.Change))} {(sums.Change > 0 ? "more" : "less")} than at the start of the {Span}.");
        }

        if (sums.Unexplained > 0)
        {
            parts.Add($"Not explained yet: {Plural.Of(sums.Unexplained, "record", "records")}.");
        }

        return string.Join(' ', parts);
    }

    private string Text(decimal amount) => new Money(amount, _recorded?.Currency ?? Pool.Currency).ToString();

    private static string Number(int year) => year.ToString(CultureInfo.InvariantCulture);
}