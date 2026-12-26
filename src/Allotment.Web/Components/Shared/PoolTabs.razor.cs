namespace Allotment.Web.Components.Shared;

/// <summary>
/// The tabs of a pool's page, which a plot's page shows above the plot too. It names the tabs, says where
/// each leads, and counts what the Records and the Rules tabs say beside their names, anew whenever
/// <see cref="ChangeNotifier"/> says something of the pool changed.
/// </summary>
public partial class PoolTabs(RecordService recordService, RecordRuleService ruleService, ChangeNotifier changes) : CancellableComponent
{
    public const string Months = "months";
    public const string Flow = "flow";
    public const string Map = "map";
    public const string Plots = "plots";
    public const string Lines = "lines";
    public const string Allotments = "allotments";
    public const string Records = "records";
    public const string Rules = "rules";

    private static readonly (string Key, string Title)[] _tabs = [(Months, "Months"), (Flow, "Flow"), (Map, "Map"), (Plots, "Plots"), (Lines, "Lines"), (Allotments, "Allotments"), (Records, "Records"), (Rules, "Rules")];

    private int _countedPoolId;
    private int _unexplained;
    private int _ties;

    [Parameter, EditorRequired]
    public int PoolId { get; set; }

    /// <summary>
    /// The tab that is shown, or the one the page is a part of.
    /// </summary>
    [Parameter, EditorRequired]
    public string Shown { get; set; } = Months;

    /// <summary>
    /// The page shows something of the tab and not the tab itself, as a plot's page does of Plots: the tab is
    /// marked and still leads to its own page.
    /// </summary>
    [Parameter]
    public bool IsAbove { get; set; }

    /// <summary>
    /// Where a tab leads, for a page that keeps more in the address than the tab; <see cref="AddressOf(int, string)"/>
    /// when there is none.
    /// </summary>
    [Parameter]
    public Func<string, string>? Address { get; set; }

    [Parameter]
    public string? Class { get; set; }

    private string Current => IsAbove ? "true" : "page";

    /// <summary>
    /// The tab an address asks for, as in "pools/4?tab=lines"; the months when it asks for none, or for one
    /// there is not.
    /// </summary>
    public static string KeyOf(string? tab) => Array.Exists(_tabs, known => known.Key == tab) ? tab ?? Months : Months;

    /// <summary>
    /// The address of a tab of a pool's page, with nothing else in it.
    /// </summary>
    public static string AddressOf(int poolId, string tab) => tab == Months ? $"pools/{poolId}" : $"pools/{poolId}?tab={tab}";

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // The page keeps the tabs when it goes on to another pool.
    protected override async Task OnParametersSetAsync()
    {
        if (_countedPoolId == PoolId) return;

        _countedPoolId = PoolId;
        await CountAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    private string AddressOf(string tab) => Address?.Invoke(tab) ?? AddressOf(PoolId, tab);

    private async Task CountAsync()
    {
        _unexplained = await recordService.GetUnexplainedCountAsync(PoolId, DisposalToken);
        _ties = (await ruleService.GetTiesAsync(PoolId, DisposalToken)).Count;
    }

    // A record, a rule, a line or a plot changed: the event comes from that code, so go back through the renderer.
    private void OnChanged(DataChange change)
    {
        if (change is DataChange.Records or DataChange.Pools or DataChange.Plots or DataChange.Plan)
        {
            _ = InvokeAsync(async () =>
            {
                await CountAsync();
                StateHasChanged();
            });
        }
    }
}