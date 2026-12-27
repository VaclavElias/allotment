using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Where the records say a pool's money really went in a month or in a year, on its page: the bands of a
/// <see cref="FlowDrawing"/>. <see cref="RecordedQueries"/> adds the records up, in the pool's currency or in
/// the one the page shows, and is asked again whenever <see cref="ChangeNotifier"/> says a record of the pool
/// changed, or the plan, a plot, a pool or a rate, since the sums name the lines and the plots and convert
/// with the rates. Which month or year is drawn is the page's to say, from its address, and the arrows ask
/// the page for another.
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
    private bool _isYear;
    private Month _month;
    private int _year;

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

    protected override async Task OnParametersSetAsync()
    {
        if (_isPlaced && _loadedIn == Currency && _placedBy == Period) return;

        _isPlaced = true;
        _loadedIn = Currency;
        _placedBy = Period;

        _isYear = Period is { IsYear: true };
        _year = Period?.Year ?? Now.Year;
        _month = Period is { IsYear: false } month ? month.First : Now;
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

        var asked = (Year: _year, Month: _month);
        var recorded = await ReadAsync(asked.Year, asked.Month);

        if (!_loads.IsLatest(request)) return;

        var placed = Placed(recorded, asked.Year, asked.Month);

        if (placed != asked)
        {
            recorded = await ReadAsync(placed.Year, placed.Month);

            if (!_loads.IsLatest(request)) return;
        }

        _recorded = recorded;
        _year = placed.Year;
        _month = placed.Month;
        _isSettled = true;
    }

    private Task<PoolRecorded?> ReadAsync(int year, Month month)
    {
        var (first, last) = _isYear ? (new Month(year, 1), new Month(year, 12)) : (month, month);

        return recordedQueries.GetPoolAsync(Pool.Id, first, last, Currency, DisposalToken);
    }

    // What is asked for, brought within the months the records cover, and with nothing asked for, a pool
    // whose records stop before this month starts at the last month that has any: that once, and not again
    // when a change brings the sums anew.
    private (int Year, Month Month) Placed(PoolRecorded? recorded, int year, Month month)
    {
        if (recorded?.First is not { } first) return (year, month);

        var last = recorded.Last is { } latest && latest > Now ? latest : Now;

        if (_isYear) return (Math.Clamp(year, first.Year, last.Year), month);

        var wanted = !_isSettled && Period is null && recorded.Last is { } lastRecord && lastRecord < Now ? lastRecord : month;

        return (year, wanted < first ? first : wanted > last ? last : wanted);
    }

    private Month Within(Month month) => month < First ? First : month > Last ? Last : month;

    // A year starts as the year of the month that was shown, and a month as the last of the year's that can be.
    private Task SetPeriodAsync(bool isYear) =>
        OnPeriod.InvokeAsync(isYear ? Core.Period.OfYear(_month.Year) : Core.Period.Of(Within(new Month(_year, 12))));

    private bool CanStep(int by) => _isYear
        ? _year + by >= First.Year && _year + by <= Last.Year
        : _month.AddMonths(by) >= First && _month.AddMonths(by) <= Last;

    private async Task StepAsync(int by)
    {
        if (!CanStep(by)) return;

        await OnPeriod.InvokeAsync(_isYear ? Core.Period.OfYear(_year + by) : Core.Period.Of(_month.AddMonths(by)));
    }

    private Task GoToNowAsync() => OnPeriod.InvokeAsync(_isYear ? Core.Period.OfYear(Now.Year) : Core.Period.Of(Now));

    // A record of the pool, a line, a plot, a pool or a rate changed: the event comes from that code, so go
    // back through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        var isOfThePlan = notice.IsAny(DataChange.Plan, DataChange.Plots, DataChange.Pools, DataChange.Rates);

        if (!isOfThePlan && !(notice.Is(DataChange.Records) && notice.MayConcern(Pool.Id))) return;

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
    private List<FlowBand> PlotBands(IEnumerable<ById<decimal>> amounts, string prefix)
    {
        var bands = new List<FlowBand>();
        var hidden = 0m;
        List<NamedPlot> own = [.. Pool.Plots.Select(plot => plot.Named)];

        foreach (var amount in amounts.OrderBy(amount => own.FindIndex(plot => plot.Id == amount.Id) is var index && index < 0 ? int.MaxValue : index).ThenBy(amount => amount.Id))
        {
            var plot = own.Find(named => named.Id == amount.Id) ?? _recorded?.Plots.FirstOrDefault(named => named.Id == amount.Id);

            if (plot is null)
            {
                hidden += amount.Amount;
            }
            else
            {
                bands.Add(new FlowBand($"plot-{plot.Id}", prefix + plot.NameIn(Pool.Id), amount.Amount, plot.Colour, IconName.Leaf, $"plots/{plot.Id}"));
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