using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// The map of a pool, on its page: what comes in, the pool, the plots its allotments give to and the
/// commitments that go out of them, as boxes joined by lines, with the records and the record rules of each
/// counted on its box, and what is wrong with a plot or a commitment said on its own. Which boxes there are, where each stands and what is connected to what is
/// <see cref="PlanMap"/>'s to say; this draws them, and makes the path of each line. The map is made of what
/// the services give for the pool's Lines, Allotments and Rules tabs, read once for the pool and again
/// whenever <see cref="ChangeNotifier"/> says a change of the plan, of a plot, of a pool or of the records
/// may be of this pool, here or in another window (D54), and it is made again when the page hands over the
/// pool loaded anew.
/// </summary>
public partial class PoolMap(PlannedLineService lineService, AllotmentRuleService ruleService, RecordQueries recordQueries, ProjectionQueries projectionQueries, RecordedQueries recordedQueries, ChangeNotifier changes, Today today) : CancellableComponent
{
    // The drawing is 1000 wide, whatever its width on the page, so a place across it is a part in a thousand:
    // where each of the four columns starts and how wide it is. Down it a unit is a pixel.
    private const int Width = 1000;
    private const double HeadHeight = 28;
    private const double BoxHeight = 44;
    private const double RowHeight = 52;

    private static readonly (int Left, int Width)[] _columns = [(0, 215), (265, 175), (490, 250), (790, 210)];
    private static readonly string[] _headings = ["Comes in", "Pools", "Plots, by their allotments", "Commitments"];

    private readonly LatestRequest _loads = new();
    private PlanMap? _map;

    // What the map is made of, as it was read last and for which pool, and the pool it was made with.
    private (List<LineSummary> Lines, List<RuleSummary> Rules, RecordUses Records, MapConcerns Concerns)? _read;
    private int? _readPoolId;
    private PoolSummary? _madeFor;

    // The box that was pressed, with what is connected to it.
    private MapPick? _picked;

    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    // How high the drawing is: the heading, and the rows of its longest column.
    private double Height => _map is null ? 0 : HeadHeight + ((_map.Rows - 1) * RowHeight) + BoxHeight;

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
            Make();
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

        InvokeFromOutside(async () =>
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

        // What is wrong is said on the boxes: the months ahead say which plot goes below nothing, and the plan
        // and the records of the month that ended last which commitment was paid more than its plan.
        var over = today.Month.AddMonths(-1);
        var ahead = await projectionQueries.GetPoolAsync(Pool.Id, token: DisposalToken);
        var planned = await projectionQueries.GetPoolAsync(Pool.Id, 1, over, DisposalToken);
        var recorded = await recordedQueries.GetPoolAsync(Pool.Id, over, over, token: DisposalToken);

        if (!_loads.IsLatest(request)) return;

        _read = (lines, rules, records, MapConcerns.Of(ahead, planned, recorded, over));
        Make();
    }

    // The box that was pressed stays pressed where the map still has it.
    private void Make()
    {
        if (_read is not { } read) return;

        _madeFor = Pool;
        _map = PlanMap.Of(Pool, read.Lines, read.Rules, read.Records, read.Concerns);
        _picked = _map.Pick(_picked?.Key);
    }

    // Presses a box, or lets go of the one that is pressed.
    private void Pick(string key) => _picked = key == _picked?.Key ? null : _map?.Pick(key);

    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // Where a column stands across the map, for a style.
    private static string Across(MapColumn column) => $"left: {Number(_columns[(int)column].Left / 10d)}%; width: {Number(_columns[(int)column].Width / 10d)}%";

    // How far down a box starts, in pixels.
    private static double TopOf(MapBox box) => HeadHeight + (box.Row * RowHeight);

    // A pool and a plot have an icon, in their colour where they have one; a planned line has none.
    private static IconName? IconOf(MapBox box) => box.Column switch
    {
        MapColumn.Pool => IconName.Folder,
        MapColumn.Plot => IconName.Leaf,
        _ => null
    };

    // A line from the end of one box to the start of another, bent so it leaves and arrives level.
    private string PathOf(MapLink link)
    {
        if (_map?.Boxes.FirstOrDefault(box => box.Key == link.From) is not { } from || _map.Boxes.FirstOrDefault(box => box.Key == link.To) is not { } to) return "";

        var start = _columns[(int)from.Column].Left + _columns[(int)from.Column].Width;
        var end = _columns[(int)to.Column].Left;
        var middle = (start + end) / 2d;
        var startHeight = TopOf(from) + (BoxHeight / 2);
        var endHeight = TopOf(to) + (BoxHeight / 2);

        return $"M{Number(start)} {Number(startHeight)} C{Number(middle)} {Number(startHeight)}, {Number(middle)} {Number(endHeight)}, {Number(end)} {Number(endHeight)}";
    }

    // A box with something wrong has the colour of a shortfall or of a notice.
    private static string? ConcernClass(MapBox box) => box.Concern is null ? null : box.IsSerious ? "has-concern theme-danger" : "has-concern theme-warning";

    private string? BoxState(MapBox box)
    {
        if (_picked is null) return null;

        if (box.Key == _picked.Key) return "is-picked";

        return _picked.Holds(box.Key) ? null : "is-dim";
    }

    private string? LinkState(MapLink link) => _picked is null ? null : _picked.Holds(link) ? "is-lit" : "is-dim";
}