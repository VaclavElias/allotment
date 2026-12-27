using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// The plan of one plot set beside the records, a year at a time, on the plot's page. The sums are
/// <see cref="ComparisonQueries"/>'s, asked anew for every year and after every change of the records of the
/// plot's pool, the plan or a rate, here or in another window; the year is kept here, while the page is open.
/// </summary>
public partial class PlotCompared(ComparisonQueries comparisonQueries, ChangeNotifier changes, Today today) : CancellableComponent
{
    private readonly LatestRequest _loads = new();
    private PlotComparison? _comparison;
    private int _loadedPlotId;
    private int _year;

    // The month shown on a narrow screen, counted from January as 0.
    private int _shown;

    /// <summary>
    /// The plot.
    /// </summary>
    [Parameter, EditorRequired]
    public required PlotSummary Plot { get; set; }

    private Month Now => _comparison?.Now ?? today.Month;

    private bool IsThisYear => _year == Now.Year;

    // The years that can be shown run from the first record that touches the plot to this year.
    private int FirstYear => Math.Min(Now.Year, _comparison?.First?.Year ?? Now.Year);

    private IReadOnlyList<Monthly<ComparedPlotSums>> Months => _comparison?.Months ?? [];

    private ComparedPlotSums Total => _comparison?.SoFar ?? ComparedPlotSums.None;

    // What a total is marked by: the months the plan covers, so the months before it starts are not held against it.
    private ComparedPlotSums TotalMarkedBy => _comparison?.PlannedSoFar ?? ComparedPlotSums.None;

    // What follows a total's planned amount where the plot's plan starts within the year: the month it is of from.
    private string? TotalNote => Months.FirstOrDefault(month => month.Sums.IsPlanned)?.Month is { Number: > 1 } start ? $" from {start.Abbreviation}" : null;

    private string Currency => _comparison?.Currency ?? "";

    // The year that is not over yet is a year to date.
    private string Label => IsThisYear ? $"{Number(_year)} so far" : Number(_year);

    // The commitments the year's months say something of, by name, then what went out with no commitment,
    // where there is any.
    private IEnumerable<Row> Rows
    {
        get
        {
            var address = $"pools/{Plot.PoolId}?tab=lines";
            var lines = Months
                .SelectMany(month => month.Sums.Lines)
                .Select(line => line.Id)
                .Distinct()
                .Select(lineId => (LineId: lineId, Name: _comparison?.LineNames.GetValueOrDefault(lineId) ?? "A commitment"))
                .OrderBy(line => line.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(line => line.LineId);

            foreach (var (lineId, name) in lines)
            {
                yield return new Row($"line-{lineId}", name, sums => sums.OfLine(lineId), Address: address);
            }

            if (Months.Any(month => month.Sums.Other != 0))
            {
                yield return new Row("other", "No commitment", sums => new ComparedAmount(null, sums.Other), IsRealAlone: true, Title: "What records gave to the plot itself, less what came back into it");
            }
        }
    }

    private static Row WentOut { get; } = new("went-out", "Went out", sums => sums.WentOut, IsStrong: true, Title: "The rows above, added up");

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // Another plot starts in this year again.
    protected override async Task OnParametersSetAsync()
    {
        if (_loadedPlotId == Plot.Id) return;

        _loadedPlotId = Plot.Id;
        _year = Now.Year;
        _shown = Now.Number - 1;

        await LoadAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // Sums that come back after another year or another plot was asked for are not the ones wanted any
    // more, and two notices of one change ask once (D58).
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var comparison = await comparisonQueries.GetPlotAsync(Plot.Id, _year, DisposalToken);

        if (_loads.IsLatest(request)) _comparison = comparison;
    }

    private bool CanStep(int by) => _year + by >= FirstYear && _year + by <= Now.Year;

    private Task StepAsync(int by) => CanStep(by) ? ShowYearAsync(_year + by) : Task.CompletedTask;

    private Task GoToNowAsync() => ShowYearAsync(Now.Year);

    // On a narrow screen the month it is now is shown first, and of a year that is over its last.
    private async Task ShowYearAsync(int year)
    {
        _year = year;
        _shown = IsThisYear ? Now.Number - 1 : 11;

        await LoadAsync();
    }

    private bool IsAhead(Month month) => month > Now;

    // Below md every month but the one shown is left out.
    private string? Narrow(int index) => index == _shown ? null : "d-none md:d-table-cell";

    // A record of the plot's pool, a line, a plot, a pool or a rate changed: the event comes from that code,
    // so go back through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        var isOfThePlan = notice.IsAny(DataChange.Plan, DataChange.Plots, DataChange.Pools, DataChange.Rates);

        if (!isOfThePlan && !(notice.Is(DataChange.Records) && notice.MayConcern(Plot.PoolId))) return;

        _ = InvokeAsync(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }

    private static string Number(int year) => year.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// A row of the table.
    /// </summary>
    /// <param name="Key">What tells the row from the others.</param>
    /// <param name="Name">What the row is called.</param>
    /// <param name="Of">The row's amount, of a month's sums or of the total's.</param>
    /// <param name="IsRealAlone">The row has no plan: only what the records say is shown.</param>
    /// <param name="IsStrong">The row adds others up, and is written heavier.</param>
    /// <param name="Title">What the row is, for whoever points at its name.</param>
    /// <param name="Address">Where the row's name leads, where it leads anywhere.</param>
    private sealed record Row(string Key, string Name, Func<ComparedPlotSums, ComparedAmount> Of, bool IsRealAlone = false, bool IsStrong = false, string? Title = null, string? Address = null);
}