using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// The plan of a pool set beside the records of its accounts, a year at a time, on the pool's Months tab. The
/// sums are <see cref="ComparisonQueries"/>'s, asked anew for every year and after every change of the pool's
/// records, the plan or a rate, here or in another window; the year is kept by whoever shows the table, which
/// is told when another is asked for, and so is the order of the plots.
/// </summary>
public partial class PoolCompared(ComparisonQueries comparisonQueries, ChangeNotifier changes, Today today) : CancellableComponent
{
    // The orders the plots can stand in: what an address calls each, and what the box that picks one does.
    private static readonly (PlotOrder Order, string Key, string Name)[] _orders =
    [
        (PlotOrder.Added, "added", "As added"),
        (PlotOrder.Name, "name", "By name"),
        (PlotOrder.Total, "total", "By total"),
        (PlotOrder.Plan, "plan", "By plan"),
        (PlotOrder.OverPlan, "over", "By over the plan")
    ];

    private readonly LatestRequest _loads = new();
    private PoolComparison? _comparison;
    private bool _isPlaced;
    private string? _loadedIn;
    private Period? _placedBy;
    private int _year;
    private int _shown;

    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    /// <summary>
    /// The currency the page shows the table in; the pool's own when it says none.
    /// </summary>
    [Parameter]
    public string? Currency { get; set; }

    /// <summary>
    /// The year to show, or a month of it, as near as there is one to show; with none, this year.
    /// </summary>
    [Parameter]
    public Period? Period { get; set; }

    /// <summary>
    /// Another year is asked for: whoever shows the table hands it back as <see cref="Period"/>.
    /// </summary>
    [Parameter]
    public EventCallback<Period> OnPeriod { get; set; }

    /// <summary>
    /// Each income has a row of its own under what came in.
    /// </summary>
    [Parameter]
    public bool ShowsIncomes { get; set; }

    /// <summary>
    /// The rows of the incomes are asked for, with true, or asked away: whoever shows the table hands it back
    /// as <see cref="ShowsIncomes"/>.
    /// </summary>
    [Parameter]
    public EventCallback<bool> OnShowsIncomes { get; set; }

    /// <summary>
    /// The order the plots stand in, as an address says it, "name", "total", "plan" or "over"; with none, or
    /// one that is not known, the order they were added in.
    /// </summary>
    [Parameter]
    public string? Order { get; set; }

    /// <summary>
    /// Another order is asked for, or with null the one the plots were added in: whoever shows the table
    /// hands it back as <see cref="Order"/>.
    /// </summary>
    [Parameter]
    public EventCallback<string?> OnOrder { get; set; }

    /// <summary>
    /// What stands at the start of the bar above the table: the switch between the plan and the records.
    /// </summary>
    [Parameter]
    public RenderFragment? Lead { get; set; }

    private Month Now => _comparison?.Now ?? today.Month;

    private bool IsThisYear => _year == Now.Year;

    // The years that can be shown run from the first record, or from the plan's start where that is earlier,
    // to this year: a year ahead has no record to set its plan beside.
    private int FirstYear => FirstYearOf(_comparison) ?? Math.Min(Now.Year, Pool.StartsOn.Year);

    private IReadOnlyList<Monthly<ComparedSums>> Months => _comparison?.Months ?? [];

    private PlotOrder ShownOrder => Array.Find(_orders, order => string.Equals(order.Key, Order, StringComparison.OrdinalIgnoreCase)).Order;

    // The plots in the order picked: as they were added, by name, or by an amount of the Total column, the
    // largest first, and by name where two are level. Over the plan is what the total is marked by, the months
    // the plan covers, and of the plots level there the one that took the most comes first.
    private IEnumerable<PlotSummary> Plots
    {
        get
        {
            var plots = _comparison?.Pool.Plots ?? [];
            var byName = StringComparer.CurrentCultureIgnoreCase;

            return ShownOrder switch
            {
                PlotOrder.Name => plots.OrderBy(plot => plot.Name, byName),
                PlotOrder.Total => plots.OrderByDescending(plot => Total.Of(plot.Id).Real).ThenBy(plot => plot.Name, byName),
                PlotOrder.Plan => plots.OrderByDescending(plot => Total.Of(plot.Id).Planned ?? 0).ThenBy(plot => plot.Name, byName),
                PlotOrder.OverPlan => plots
                    .OrderByDescending(plot => Over(TotalMarkedBy.Of(plot.Id)))
                    .ThenByDescending(plot => Total.Of(plot.Id).Real)
                    .ThenBy(plot => plot.Name, byName),
                _ => plots
            };
        }
    }

    private ComparedSums Total => _comparison?.SoFar ?? ComparedSums.None;

    // What a total is marked by: the months the plan covers, so the months before it starts are not held against it.
    private ComparedSums TotalMarkedBy => _comparison?.PlannedSoFar ?? ComparedSums.None;

    // What follows a total's planned amount where the plan starts within the year: the month it is of from.
    private string? TotalNote => (_comparison?.Pool ?? Pool).StartsOn is var start && start.Year == _year && start.Number > 1 ? $" from {start.Abbreviation}" : null;

    private string ShownIn => _comparison?.Currency ?? Pool.Currency;

    // The year that is not over yet is a year to date.
    private string Label => IsThisYear ? $"{Number(_year)} so far" : Number(_year);

    private string RecordsAddress => $"pools/{Pool.Id}?tab=records";

    private string LinesAddress => $"pools/{Pool.Id}?tab=lines";

    // The Records tab, searching for what a plot's total of the year adds up: the records of the year that are
    // given to the plot or pay a commitment out of it.
    private string RecordsOf(PlotSummary plot) =>
        $"{RecordsAddress}&find={Uri.EscapeDataString($"{RecordSearch.PlotTerm(plot.Name)} {RecordSearch.DateTerm(Core.Period.OfYear(_year))}")}";

    private string PartsTitle => ShowsIncomes ? "Hide the incomes" : "Show each income";

    // The planned incomes the year's months say something of, by name.
    private IEnumerable<(int LineId, string Name)> Incomes => Months
        .SelectMany(month => month.Sums.Incomes)
        .Select(income => income.Id)
        .Distinct()
        .Select(lineId => (lineId, _comparison?.IncomeNames.GetValueOrDefault(lineId) ?? "An income"))
        .OrderBy(income => income.Item2, StringComparer.CurrentCultureIgnoreCase)
        .ThenBy(income => income.lineId);

    // What went out of no plot of the pool and what nobody explained, each where the year has any.
    private IEnumerable<Line> OtherLines
    {
        get
        {
            if (Months.Any(month => month.Sums.Elsewhere != 0))
            {
                yield return new Line("elsewhere", "Elsewhere", sums => new ComparedAmount(null, sums.Elsewhere), IsRealAlone: true, Title: "What went out of plots of other pools, and to a commitment that goes out of no plot");
            }

            if (Months.Any(month => month.Sums.Unexplained != 0))
            {
                yield return new Line("unexplained", "Not explained", sums => new ComparedAmount(null, sums.Unexplained), IsRealAlone: true, Title: "The money out that nobody explained yet", Address: RecordsAddress);
            }
        }
    }

    // What went out, what came in and what that left, and what the transfers moved where the year has any.
    // Under what came in stand the incomes it is made of, when they are asked for: each planned income, and
    // what came in as none of them.
    private IEnumerable<Line> FootLines
    {
        get
        {
            var incomes = Incomes.ToList();

            yield return new Line("went-out", "Went out", sums => sums.WentOut, IsStrong: true, Title: "The rows above, added up");
            yield return new Line("came-in", "Came in", sums => sums.CameIn, IsIncome: true, HasParts: incomes.Count > 0);

            if (ShowsIncomes && incomes.Count > 0)
            {
                foreach (var (lineId, name) in incomes)
                {
                    yield return new Line($"income-{lineId}", name, sums => sums.OfIncome(lineId), IsIncome: true, IsPart: true, Address: LinesAddress);
                }

                if (Months.Any(month => month.Sums.OtherIncome != 0))
                {
                    yield return new Line("other-income", "Other income", sums => new ComparedAmount(null, sums.OtherIncome), IsRealAlone: true, IsPart: true, Title: "What came in as no planned income");
                }
            }
            yield return new Line("left", "Left", sums => sums.Left, IsIncome: true, IsStrong: true, Title: "What came in less what went out");

            if (Months.Any(month => month.Sums.Moved != 0))
            {
                yield return new Line("moved", "Transfers", sums => new ComparedAmount(null, sums.Moved), IsRealAlone: true, IsSigned: true, Title: "What the transfers brought in less what they took out: neither income nor spending");
            }
        }
    }

    // What is said where the plan starts within the year or after it.
    private string? StartText => (_comparison?.Pool ?? Pool).StartsOn is var start && start > new Month(_year, 1)
        ? $" The plan starts in {start.Name}: the months before it have the records alone, and Total has the plan of the months from then and is marked by them."
        : null;

    // What is said where an account keeps another currency than the table's: the rate, and that it is today's.
    private string? ConvertedText => _comparison is { Recorded.ConvertedFrom.Count: > 0 } comparison
        ? $" The records of an account in {string.Join(" or ", comparison.Recorded.ConvertedFrom)} are converted at the rate in use today, not at the rate of their day: {RateText.Of(comparison.Recorded.Rates, comparison.Recorded.ConvertedFrom, comparison.Currency)}."
        : null;

    protected override void OnInitialized() => changes.Changed += OnChanged;

    protected override async Task OnParametersSetAsync()
    {
        if (_isPlaced && _loadedIn == Currency && _placedBy == Period) return;

        _isPlaced = true;
        _loadedIn = Currency;
        _placedBy = Period;

        ShowYear(Math.Min(Period?.Year ?? Now.Year, Now.Year));
        await LoadAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // The first year a comparison can be shown of: that of the first record, or of the plan's start where
    // that is earlier, and no later than this year.
    private static int? FirstYearOf(PoolComparison? comparison) => comparison is null
        ? null
        : Math.Min(comparison.Now.Year, Math.Min(comparison.Recorded.First?.Year ?? comparison.Now.Year, comparison.Pool.StartsOn.Year));

    // On a narrow screen the month it is now is shown first, and of a year that is over its last.
    private void ShowYear(int year)
    {
        _year = year;
        _shown = IsThisYear ? Now.Number - 1 : 11;
    }

    // The year asked for is read, which says from when there are records, and an earlier year than any
    // there is gives way to the first. The sums are taken in with the year they are of, and only where
    // nothing else was asked for meanwhile (D58): the year gives way to no answer that was dropped.
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var year = _year;
        var comparison = await comparisonQueries.GetPoolAsync(Pool.Id, year, Currency, DisposalToken);

        if (!_loads.IsLatest(request)) return;

        if (FirstYearOf(comparison) is { } firstYear && year < firstYear)
        {
            year = firstYear;
            comparison = await comparisonQueries.GetPoolAsync(Pool.Id, year, Currency, DisposalToken);

            if (!_loads.IsLatest(request)) return;
        }

        _comparison = comparison;

        if (year != _year) ShowYear(year);
    }

    private bool CanStep(int by) => _year + by >= FirstYear && _year + by <= Now.Year;

    private async Task StepAsync(int by)
    {
        if (!CanStep(by)) return;

        await OnPeriod.InvokeAsync(Core.Period.OfYear(_year + by));
    }

    private Task GoToNowAsync() => OnPeriod.InvokeAsync(Core.Period.OfYear(Now.Year));

    private bool IsAhead(Month month) => month > Now;

    private Task ToggleIncomesAsync() => OnShowsIncomes.InvokeAsync(!ShowsIncomes);

    // What the records say beyond the plan, and below zero what they left of it.
    private static decimal Over(ComparedAmount amount) => amount.Real - (amount.Planned ?? 0);

    private Task SetOrderAsync(ChangeEventArgs change)
    {
        var picked = Array.Find(_orders, order => order.Key == change.Value?.ToString());

        return OnOrder.InvokeAsync(picked.Order == PlotOrder.Added ? null : picked.Key);
    }

    // Below md every month but the one shown is left out.
    private string? Narrow(int index) => index == _shown ? null : "d-none md:d-table-cell";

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

    private static string Number(int year) => year.ToString(CultureInfo.InvariantCulture);

    // The order the plots stand in: the one they were added in, which comes first, until another is picked.
    private enum PlotOrder
    {
        Added,
        Name,
        Total,
        Plan,
        OverPlan
    }

    /// <summary>
    /// A row of the table that is no plot's.
    /// </summary>
    /// <param name="Key">What tells the row from the others.</param>
    /// <param name="Name">What the row is called.</param>
    /// <param name="Of">The row's amount, of a month's sums or of the total's.</param>
    /// <param name="IsIncome">Less than planned is marked, once the month is over, and not more.</param>
    /// <param name="IsRealAlone">The plan says nothing of the row.</param>
    /// <param name="IsSigned">An amount above zero takes a plus.</param>
    /// <param name="IsStrong">The row is one of the sums the others lead to.</param>
    /// <param name="Title">What the row adds up, said under the pointer.</param>
    /// <param name="Address">Where the row's name leads, where it leads anywhere.</param>
    /// <param name="HasParts">The row has rows of what it is made of, which an arrow beside its name shows and hides.</param>
    /// <param name="IsPart">The row is one of those, and stands a step in.</param>
    private sealed record Line(string Key, string Name, Func<ComparedSums, ComparedAmount> Of, bool IsIncome = false, bool IsRealAlone = false, bool IsSigned = false, bool IsStrong = false, string? Title = null, string? Address = null, bool HasParts = false, bool IsPart = false);
}