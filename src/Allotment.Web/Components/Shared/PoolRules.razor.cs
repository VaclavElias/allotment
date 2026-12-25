namespace Allotment.Web.Components.Shared;

/// <summary>
/// The allotment rules of a pool, on its page, by the name of the plot each gives to. It changes them through
/// <see cref="AllotmentRuleService"/> and loads them again whenever <see cref="ChangeNotifier"/> says the plan
/// or a plot changed.
/// </summary>
public partial class PoolRules(AllotmentRuleService ruleService, ChangeNotifier changes) : CancellableComponent
{
    private List<AllotmentRule>? _rules;
    private int _loadedPoolId;
    private bool _isAdding;
    private AllotmentRule? _editing;
    private int? _deletingId;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    [Parameter, EditorRequired]
    public required Pool Pool { get; set; }

    /// <summary>
    /// The first of the pool's months ahead, which says what each rule comes to; null when it is not known.
    /// </summary>
    [Parameter]
    public PoolMonth? MonthInHand { get; set; }

    private List<AllotmentRule> OwnRules => _rules?.FindAll(rule => rule.PoolId == Pool.Id) ?? [];

    private List<AllotmentRule> OtherRules => _rules?.FindAll(rule => rule.PoolId != Pool.Id) ?? [];

    protected override void OnInitialized() => changes.Changed += OnChanged;

    // The page hands over a pool loaded anew after every change, so the rules are loaded once for each pool
    // and after that when the notifier says so.
    protected override async Task OnParametersSetAsync()
    {
        if (_loadedPoolId == Pool.Id) return;

        _loadedPoolId = Pool.Id;
        _rules = InOrder(await ruleService.GetPoolRulesAsync(Pool.Id, DisposalToken));
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // The rules by the name of the plot each gives to, the pool's own plots first and then each other pool's,
    // and those of other pools by the pool that gives. The order the rules are worked out in matters only
    // between two that give to one plot, and those two keep it.
    private List<AllotmentRule> InOrder(List<AllotmentRule> rules) =>
    [
        .. rules
            .OrderBy(rule => rule.Plot?.PoolId == Pool.Id ? 0 : 1)
            .ThenBy(rule => rule.Plot?.Pool?.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(rule => rule.Plot?.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(rule => rule.Pool?.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(rule => rule.Position)
            .ThenBy(rule => rule.Id)
    ];

    // What a rule moved in the month in hand: one of this pool's by what it took, and one of another pool by
    // what it gave to a plot of this one. A rule that does not hold in that month comes to nothing.
    private MovedAmounts? MovedBy(AllotmentRule rule)
    {
        if (MonthInHand is null) return null;

        return MovedAmounts.Of(rule, rule.PoolId == Pool.Id ? MonthInHand.Sums.Allotments : MonthInHand.Sums.Plots.SelectMany(plot => plot.Allotments));
    }

    private async Task DeleteAsync(AllotmentRule rule)
    {
        await ruleService.DeleteAsync(rule.Id, DisposalToken);
        _deletingId = null;
    }

    // A rule changed, or a plot that one names: the event comes from that code, so go back through the renderer.
    private void OnChanged(DataChange change)
    {
        if (change is not (DataChange.Plan or DataChange.Plots)) return;

        _ = InvokeAsync(async () =>
        {
            _rules = InOrder(await ruleService.GetPoolRulesAsync(Pool.Id, DisposalToken));
            StateHasChanged();
        });
    }
}