namespace Allotment.Web.Components.Shared;

/// <summary>
/// The allotment rules of a pool, on its page, by the name of the plot each gives to. It changes them through
/// <see cref="AllotmentRuleService"/> and loads them again whenever <see cref="ChangeNotifier"/> says the plan,
/// a plot or a pool changed, here or in another window: a rule names its plot and the pool that gives.
/// </summary>
public partial class PoolRules(AllotmentRuleService ruleService, ChangeNotifier changes) : CancellableComponent
{
    private readonly LatestRequest _loads = new();
    private List<RuleSummary>? _rules;
    private int _loadedPoolId;
    private bool _isAdding;
    private RuleSummary? _editing;
    private int? _deletingId;

    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    /// <summary>
    /// The first of the pool's months ahead, which says what each rule comes to; null when it is not known.
    /// </summary>
    [Parameter]
    public Monthly<ProjectedPool>? MonthInHand { get; set; }

    private List<RuleSummary> OwnRules => _rules?.FindAll(rule => rule.TakesFrom(Pool.Id)) ?? [];

    private List<RuleSummary> OtherRules => _rules?.FindAll(rule => !rule.TakesFrom(Pool.Id)) ?? [];

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // The page hands over a pool loaded anew after every change, so the rules are loaded once for each pool
    // and after that when the notifier says so.
    protected override async Task OnParametersSetAsync()
    {
        if (_loadedPoolId == Pool.Id) return;

        _loadedPoolId = Pool.Id;
        await LoadAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // The rules by the name of the plot each gives to, the pool's own plots first and then each other pool's,
    // and those of other pools by the pool that gives. The order the rules are worked out in matters only
    // between two that give to one plot, and those two keep it: they come in that order, and the sort
    // leaves two it does not tell apart as they came.
    private List<RuleSummary> InOrder(List<RuleSummary> rules) =>
    [
        .. rules
            .OrderBy(rule => rule.Plot?.PoolId == Pool.Id ? 0 : 1)
            .ThenBy(rule => rule.Plot?.PoolName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(rule => rule.Plot?.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(rule => rule.From?.Name, StringComparer.CurrentCultureIgnoreCase)
    ];

    // What a rule moved in the month in hand: one of this pool's by what it took, and one of another pool by
    // what it gave to a plot of this one. A rule that does not hold in that month comes to nothing.
    private MovedAmounts? MovedBy(RuleSummary rule)
    {
        if (MonthInHand is null) return null;

        return MovedAmounts.Of(rule, rule.TakesFrom(Pool.Id) ? MonthInHand.Sums.Allotments : MonthInHand.Sums.Plots.SelectMany(plot => plot.Allotments));
    }

    // A change the user made takes no token: it is stored whatever page is shown by then. A rule that was
    // gone already, by a change this window did not hear of, brings no notice: the rules are read again.
    private async Task DeleteAsync(RuleSummary rule)
    {
        var result = await ruleService.DeleteAsync(rule.Id);
        _deletingId = null;

        if (ChangeText.IsBehind(result))
        {
            await LoadAsync();
        }
    }

    // A rule changed, or a plot or a pool that one names: the event comes from that code, so go back
    // through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        if (!notice.IsAny(DataChange.Plan, DataChange.Plots, DataChange.Pools)) return;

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

        var rules = InOrder(await ruleService.GetPoolRulesAsync(Pool.Id, DisposalToken));

        if (_loads.IsLatest(request)) _rules = rules;
    }
}