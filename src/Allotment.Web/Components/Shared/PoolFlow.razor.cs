using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Where a pool's money goes in one month, as a drawing on its page. The page loads the projection and hands it
/// over; the names of what comes in and of the plots of other pools come from the lines and the rules, which
/// are loaded here and again whenever <see cref="ChangeNotifier"/> says the plan or a plot changed.
/// </summary>
public partial class PoolFlow(PlannedLineService lineService, AllotmentRuleService ruleService, ChangeNotifier changes) : CancellableComponent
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
    private int _loadedPoolId;
    private int _shown;

    [Parameter, EditorRequired]
    public required PoolProjection Projection { get; set; }

    private Pool Pool => Projection.Pool;

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // The page hands over a projection worked out anew after every change, so the names are loaded once for
    // each pool and after that when the notifier says so. Fewer months can leave the month shown behind.
    protected override async Task OnParametersSetAsync()
    {
        _shown = Math.Clamp(_shown, 0, Math.Max(0, Projection.Months.Count - 1));

        if (_loadedPoolId == Pool.Id) return;

        _loadedPoolId = Pool.Id;
        await LoadAsync();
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

    // What comes into the pool in a month: each income, what other pools give to plots of this one, and, when
    // the plan allots more than comes in, what is taken from the remainder.
    private List<Band> ComesIn(PoolMonth month)
    {
        var bands = new List<Band>();

        foreach (var income in month.Sums.Incomes.GroupBy(income => income.LineId))
        {
            bands.Add(new Band($"line-{income.Key}", _lines?.Find(line => line.Id == income.Key)?.Name ?? "Income", income.Sum(line => line.Amount), Pool.Colour));
        }

        foreach (var given in month.Sums.Plots.SelectMany(plot => plot.Allotments).Where(allotment => allotment.FromPoolId != Pool.Id).GroupBy(allotment => allotment.FromPoolId))
        {
            var from = _rules?.Find(rule => rule.PoolId == given.Key)?.Pool;
            Money? taken = from is null || from.Currency == Pool.Currency ? null : new Money(given.Sum(allotment => allotment.Taken), from.Currency);

            bands.Add(new Band($"pool-{given.Key}", $"From {from?.Name ?? "another pool"}", given.Sum(allotment => allotment.Given), from?.Colour, IconName.Folder, Other: taken));
        }

        if (month.Sums.Allotted > month.Sums.Income)
        {
            bands.Add(new Band("remainder", "From what was not allotted", month.Sums.Allotted - month.Sums.Income, null, IsPlain: true));
        }

        bands.RemoveAll(band => band.Amount <= 0);

        return bands;
    }

    // Where it goes: each plot of the pool with what it was given, by this pool and by others, the plots of
    // other pools this one gives to, and what no allotment took.
    private List<Band> GoesTo(PoolMonth month)
    {
        var bands = new List<Band>();

        foreach (var plot in Pool.Plots)
        {
            if (month.Of(plot.Id) is not { } sums) continue;

            bands.Add(new Band($"plot-{plot.Id}", plot.Name, sums.Received, plot.Colour, IconName.Leaf, $"plots/{plot.Id}"));
        }

        foreach (var taken in month.Sums.Allotments.Where(allotment => !Pool.Plots.Exists(plot => plot.Id == allotment.PlotId)).GroupBy(allotment => allotment.PlotId))
        {
            var plot = _rules?.Find(rule => rule.PlotId == taken.Key)?.Plot;
            var to = plot?.Pool;
            var name = plot is null ? "A plot of another pool" : to is null ? plot.Name : $"{to.Name}: {plot.Name}";
            Money? given = to is null || to.Currency == Pool.Currency ? null : new Money(taken.Sum(allotment => allotment.Given), to.Currency);

            bands.Add(new Band($"plot-{taken.Key}", name, taken.Sum(allotment => allotment.Taken), plot?.Colour, IconName.Leaf, Other: given));
        }

        if (month.Sums.Income > month.Sums.Allotted)
        {
            bands.Add(new Band("remainder", "Not allotted", month.Sums.Income - month.Sums.Allotted, null, IsPlain: true));
        }

        bands.RemoveAll(band => band.Amount <= 0);

        return bands;
    }

    // The month's bands with their places; null for a month in which nothing moves.
    private Drawing? Draw(PoolMonth month)
    {
        var comesIn = ComesIn(month);
        var goesTo = GoesTo(month);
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

    // The month's sums in words, which is the drawing for whoever does not see it.
    private string Summary(PoolMonth month)
    {
        var sums = month.Sums;
        var fromOthers = sums.Plots.SelectMany(plot => plot.Allotments).Where(allotment => allotment.FromPoolId != Pool.Id).Sum(allotment => allotment.Given);
        var parts = new List<string> { $"{Text(sums.Income)} comes in" };

        if (fromOthers > 0)
        {
            parts.Add($"other pools give {Text(fromOthers)}");
        }

        parts.Add($"the pool allots {Text(sums.Allotted)}");

        var last = sums.Income >= sums.Allotted
            ? $"{Text(sums.Income - sums.Allotted)} of the month is not allotted"
            : $"{Text(sums.Allotted - sums.Income)} is taken from what was not allotted";

        return $"{string.Join(", ", parts)} and {last}.";
    }

    private string Text(decimal amount) => new Money(amount, Pool.Currency).ToString();

    // A band's amount, in the pool's currency, and after it in brackets the same money in another pool's.
    private string AmountText(Band band)
    {
        var amount = new Money(band.Amount, Pool.Currency).AmountText;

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