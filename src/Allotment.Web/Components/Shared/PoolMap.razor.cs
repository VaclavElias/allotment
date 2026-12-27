using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// The map of a pool, on its page: what comes in, the pool, the plots its allotments give to and the
/// commitments that go out of them, as boxes joined by lines, with the records and the record rules of each
/// counted on its box. It is made of what the services give for the pool's Lines, Allotments and Rules tabs,
/// read once for the pool and again whenever <see cref="ChangeNotifier"/> says a change of the plan, of a
/// plot, of a pool or of the records may be of this pool, here or in another window (D54), and it is drawn
/// again when the page hands over the pool loaded anew. What belongs to a pool the user has no
/// access to has no name on it and leads nowhere: the pools that give are one box, "Another pool", and the
/// plots that are given to are one, "A plot of another pool" (D66).
/// </summary>
public partial class PoolMap(PlannedLineService lineService, AllotmentRuleService ruleService, RecordQueries recordQueries, ChangeNotifier changes) : CancellableComponent
{
    // The drawing is 1000 wide, whatever its width on the page, so a place across it is a part in a thousand:
    // where each of the four columns starts and how wide it is. Down it a unit is a pixel.
    private const int Width = 1000;
    private const double HeadHeight = 28;
    private const double BoxHeight = 44;
    private const double RowHeight = 52;
    private const int IncomeColumn = 0;
    private const int PoolColumn = 1;
    private const int PlotColumn = 2;
    private const int CommitmentColumn = 3;

    private static readonly (int Left, int Width)[] _columns = [(0, 215), (265, 175), (490, 250), (790, 210)];
    private static readonly string[] _headings = ["Comes in", "Pools", "Plots, by their allotments", "Commitments"];

    private readonly LatestRequest _loads = new();
    private Map? _map;

    // What the map is made of, as it was read last and for which pool, and the pool it was drawn with.
    private (List<LineSummary> Lines, List<RuleSummary> Rules, RecordUses Records)? _read;
    private int? _readPoolId;
    private PoolSummary? _madeFor;

    // The box that was pressed, by its key, and what is connected to it: what leads to it, and what it leads to.
    private string? _picked;
    private HashSet<string> _before = [];
    private HashSet<string> _after = [];

    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    protected override void OnInitialized() => changes.Changed += OnChanged;

    protected override async Task OnParametersSetAsync()
    {
        if (_readPoolId != Pool.Id)
        {
            _readPoolId = Pool.Id;
            await LoadAsync();
        }
        else if (!ReferenceEquals(_madeFor, Pool))
        {
            // The pool's own plots, their names and colours, are drawn from the pool the page hands over.
            Draw();
        }
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // A line, a rule, a plot, a pool or a record that may be of this pool changed: the event comes from
    // that code, so go back through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        if (!notice.IsAny(DataChange.Plan, DataChange.Plots, DataChange.Pools, DataChange.Records) || !notice.MayConcern(Pool.Id)) return;

        _ = InvokeAsync(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }

    // Two notices of one change ask once, and an answer that another load overtook is dropped (D58).
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var lines = await lineService.GetPoolLinesAsync(Pool.Id, DisposalToken);
        var rules = await ruleService.GetPoolRulesAsync(Pool.Id, DisposalToken);
        var records = await recordQueries.GetUsesAsync(Pool.Id, DisposalToken);

        if (!_loads.IsLatest(request)) return;

        _read = (lines, rules, records);
        Draw();
    }

    // The box that was pressed stays pressed where the map still has it.
    private void Draw()
    {
        if (_read is not { } read) return;

        var picked = _picked;

        _madeFor = Pool;
        _map = Make(read.Lines, read.Rules, read.Records);
        _picked = null;
        Pick(picked);
    }

    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // Where a column stands across the map, for a style.
    private static string Across(int column) => $"left: {Number(_columns[column].Left / 10d)}%; width: {Number(_columns[column].Width / 10d)}%";

    // With no id, the key of the one box that stands for the pools, or the plots, the user has no access to.
    private static string PoolKey(int? poolId) => $"pool-{poolId}";

    private static string PlotKey(int? plotId) => $"plot-{plotId}";

    private static string LineKey(int lineId) => $"line-{lineId}";

    // A line from the end of one box to the start of another, bent so it leaves and arrives level.
    private static string PathBetween(Box from, Box to)
    {
        var start = _columns[from.Column].Left + _columns[from.Column].Width;
        var end = _columns[to.Column].Left;
        var middle = (start + end) / 2d;
        var startHeight = from.Top + (BoxHeight / 2);
        var endHeight = to.Top + (BoxHeight / 2);

        return $"M{Number(start)} {Number(startHeight)} C{Number(middle)} {Number(startHeight)}, {Number(middle)} {Number(endHeight)}, {Number(end)} {Number(endHeight)}";
    }

    // What stands under a name: what the thing is, then its records and its record rules where it has any.
    private static string Note(string what, int records, int recordRules)
    {
        List<string> parts = [what];

        if (records > 0)
        {
            parts.Add(Plural.Of(records, "record", "records"));
        }

        if (recordRules > 0)
        {
            parts.Add(Plural.Of(recordRules, "rule", "rules"));
        }

        return string.Join(" \u00B7 ", parts);
    }

    // The boxes column by column and the lines between them. A plot stands beside its commitments, in the
    // middle of them, and a commitment shared by several plots stands with the first of them.
    private Map Make(List<LineSummary> lines, List<RuleSummary> rules, RecordUses records)
    {
        var byName = StringComparer.CurrentCultureIgnoreCase;
        var boxes = new Dictionary<string, Box>();
        var links = new List<(string From, string To, Colour? Colour)>();
        var ownRules = rules.Where(rule => rule.TakesFrom(Pool.Id)).ToList();

        string LineNote(LineSummary line) => Note(line.Amount.ToString(), records.OfLine(line.Id), records.RulesOfLine(line.Id));

        string LineName(LineSummary line) => line.IsOf(Pool.Id) ? line.Name : $"{line.Pool?.Name ?? "Another pool"}: {line.Name}";

        string? LineHref(LineSummary line) => line.Pool is { } pool ? $"pools/{pool.Id}?tab=lines" : null;

        string Gives(List<RuleSummary> given) => given.Count switch
        {
            0 => "No allotment",
            1 => RuleText.Short(given[0]),
            _ => Plural.Of(given.Count, "allotment", "allotments")
        };

        // The plots: the pool's own by name, then those of other pools its allotments give to or its
        // commitments go out of, by their pool's name and their own.
        var otherPlots = ownRules.Select(rule => rule.Plot)
            .Concat(lines.SelectMany(line => line.Parts).Select(part => part.Plot))
            .OfType<NamedPlot>()
            .Where(plot => plot.PoolId != Pool.Id)
            .DistinctBy(plot => plot.Id)
            .OrderBy(plot => plot.PoolName, byName)
            .ThenBy(plot => plot.Name, byName);
        List<NamedPlot> plots = [.. Pool.Plots.OrderBy(plot => plot.Name, byName).ThenBy(plot => plot.Id).Select(plot => plot.Named), .. otherPlots];
        var placeOfPlot = plots.Select((plot, index) => (plot.Id, index)).ToDictionary(placed => placed.Id, placed => placed.index);

        // A commitment stands with the first of its plots, and one with no plot the user sees after them all.
        var commitments = lines.Where(line => line.Kind == PlannedLineKind.Commitment).ToList();
        var commitmentsOfPlot = commitments
            .Where(line => line.Parts.Any(part => placeOfPlot.ContainsKey(part.PlotId)))
            .ToLookup(line => line.Parts.Where(part => placeOfPlot.ContainsKey(part.PlotId)).Min(part => placeOfPlot[part.PlotId]));
        var row = 0;

        foreach (var plot in plots)
        {
            var paid = commitmentsOfPlot[placeOfPlot[plot.Id]].ToList();
            var gives = Gives([.. rules.Where(rule => rule.Plot?.Id == plot.Id)]);
            var top = HeadHeight + ((row + ((Math.Max(paid.Count, 1) - 1) / 2d)) * RowHeight);

            boxes[PlotKey(plot.Id)] = new Box(PlotKey(plot.Id), plot.NameIn(Pool.Id), Note(gives, records.OfPlot(plot.Id), records.RulesOfPlot(plot.Id)), $"plots/{plot.Id}", IconName.Leaf, plot.Colour, PlotColumn, top);

            foreach (var line in paid)
            {
                boxes[LineKey(line.Id)] = new Box(LineKey(line.Id), LineName(line), LineNote(line), LineHref(line), null, null, CommitmentColumn, HeadHeight + (row * RowHeight));
                row++;
            }

            row += paid.Count == 0 ? 1 : 0;
        }

        // What the pool allots to plots of pools the user has no access to: one box, under the plots.
        if (ownRules.FindAll(rule => rule.Plot is null) is { Count: > 0 } givenElsewhere)
        {
            boxes[PlotKey(null)] = new Box(PlotKey(null), "A plot of another pool", Gives(givenElsewhere), null, IconName.Leaf, null, PlotColumn, HeadHeight + (row * RowHeight));
            links.Add((PoolKey(Pool.Id), PlotKey(null), null));
            row++;
        }

        foreach (var line in commitments.Where(line => !boxes.ContainsKey(LineKey(line.Id))))
        {
            var where = line.HasPartElsewhere ? "out of a plot of another pool" : "out of no plot";

            boxes[LineKey(line.Id)] = new Box(LineKey(line.Id), LineName(line), Note($"{line.Amount}, {where}", records.OfLine(line.Id), records.RulesOfLine(line.Id)), LineHref(line), null, null, CommitmentColumn, HeadHeight + (row * RowHeight));
            row++;
        }

        foreach (var line in commitments)
        {
            links.AddRange(line.Parts.Where(part => placeOfPlot.ContainsKey(part.PlotId)).Select(part => (PlotKey(part.PlotId), LineKey(line.Id), plots[placeOfPlot[part.PlotId]].Colour)));
        }

        // What comes in, by name, with the pool in the middle of it and under the pool the other pools whose
        // allotments give to its plots.
        var incomes = lines.Where(line => line.Kind == PlannedLineKind.Income && line.IsOf(Pool.Id)).ToList();
        var poolTop = HeadHeight + ((Math.Max(incomes.Count, 1) - 1) / 2d * RowHeight);

        boxes[PoolKey(Pool.Id)] = new Box(PoolKey(Pool.Id), Pool.Name, ownRules.Count == 0 ? "No allotments yet" : Plural.Of(ownRules.Count, "allotment", "allotments"), $"pools/{Pool.Id}?tab=allotments", IconName.Folder, Pool.Colour, PoolColumn, poolTop);

        for (var index = 0; index < incomes.Count; index++)
        {
            var line = incomes[index];

            boxes[LineKey(line.Id)] = new Box(LineKey(line.Id), line.Name, LineNote(line), $"pools/{Pool.Id}?tab=lines", null, null, IncomeColumn, HeadHeight + (index * RowHeight));
            links.Add((LineKey(line.Id), PoolKey(Pool.Id), Pool.Colour));
        }

        // The pools the user has no access to are one group, with no id, and one box.
        var givers = rules.Where(rule => !rule.TakesFrom(Pool.Id)).GroupBy(rule => rule.From?.Id).OrderBy(giver => giver.First().From?.Name ?? "Another pool", byName).ToList();

        for (var index = 0; index < givers.Count; index++)
        {
            var giver = givers[index];
            var from = giver.First().From;

            boxes[PoolKey(giver.Key)] = new Box(PoolKey(giver.Key), from?.Name ?? "Another pool", $"Gives to {Plural.Of(giver.Select(rule => rule.Plot?.Id).Distinct().Count(), "plot", "plots")} here", from is null ? null : $"pools/{from.Id}?tab=map", IconName.Folder, from?.Colour, PoolColumn, poolTop + ((index + 1) * RowHeight));
        }

        foreach (var gift in rules.Select(rule => (From: rule.From?.Id, Plot: rule.Plot?.Id)).Distinct())
        {
            if (gift.Plot is not { } plotId || !placeOfPlot.TryGetValue(plotId, out var place)) continue;

            links.Add((PoolKey(gift.From), PlotKey(plotId), plots[place].Colour));
        }

        var height = boxes.Values.Max(box => box.Top) + BoxHeight;

        return new Map([.. boxes.Values], [.. links.Select(link => new Link(link.From, link.To, link.Colour, PathBetween(boxes[link.From], boxes[link.To])))], height);
    }

    // Presses a box, or lets go of the one that is pressed: what leads to it and what it leads to are found
    // by following the lines both ways.
    private void Pick(string? key)
    {
        _picked = key is null || key == _picked || _map is null || !_map.Boxes.Exists(box => box.Key == key) ? null : key;
        _before = [];
        _after = [];

        if (_picked is null || _map is null) return;

        _before = Reached(_picked, link => link.To, link => link.From);
        _after = Reached(_picked, link => link.From, link => link.To);
    }

    private HashSet<string> Reached(string start, Func<Link, string> near, Func<Link, string> far)
    {
        HashSet<string> reached = [start];
        var grew = true;

        while (grew)
        {
            grew = false;

            foreach (var link in _map!.Links)
            {
                if (reached.Contains(near(link)) && reached.Add(far(link)))
                {
                    grew = true;
                }
            }
        }

        return reached;
    }

    private string? BoxState(Box box)
    {
        if (_picked is null) return null;

        if (box.Key == _picked) return "is-picked";

        return _before.Contains(box.Key) || _after.Contains(box.Key) ? null : "is-dim";
    }

    private string? LinkState(Link link)
    {
        if (_picked is null) return null;

        var isLit = (_before.Contains(link.From) && _before.Contains(link.To)) || (_after.Contains(link.From) && _after.Contains(link.To));

        return isLit ? "is-lit" : "is-dim";
    }

    // A pool and a plot have an icon, in their colour where they have one; a planned line has none.
    private sealed record Box(string Key, string Name, string Note, string? Href, IconName? Icon, Colour? Colour, int Column, double Top);

    private sealed record Link(string From, string To, Colour? Colour, string Path);

    private sealed record Map(List<Box> Boxes, List<Link> Links, double Height);
}