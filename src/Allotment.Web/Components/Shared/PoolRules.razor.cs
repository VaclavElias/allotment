namespace Allotment.Web.Components.Shared;

/// <summary>
/// The allotment rules of a pool, on its page. It changes them through <see cref="AllotmentRuleService"/> and
/// loads them again whenever <see cref="ChangeNotifier"/> says the plan or a plot changed.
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
        _rules = await ruleService.GetPoolRulesAsync(Pool.Id, DisposalToken);
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // What a rule takes from this pool in the month in hand, or what a rule of another pool gives to a plot of
    // this one, in this pool's currency. A rule that does not hold in that month comes to nothing.
    private Money? Gives(AllotmentRule rule)
    {
        if (MonthInHand is null) return null;

        var (taken, given) = MovedBy(rule, MonthInHand);

        return new Money(rule.PoolId == Pool.Id ? taken : given, Pool.Currency);
    }

    // The same amount at the other end of a rule between two pools whose currencies differ: what the plot's
    // pool is given by a rule of this pool, or what the other pool takes for a rule of its own. Null for a
    // rule within one currency.
    private Money? OtherSide(AllotmentRule rule)
    {
        if (MonthInHand is null || rule.Pool is not { } from || rule.Plot?.Pool is not { } to || from.Currency == to.Currency) return null;

        var (taken, given) = MovedBy(rule, MonthInHand);

        return rule.PoolId == Pool.Id ? new Money(given, to.Currency) : new Money(taken, from.Currency);
    }

    // What a rule took from its pool and gave to its plot in a month, each in the currency of its own pool.
    private (decimal Taken, decimal Given) MovedBy(AllotmentRule rule, PoolMonth month)
    {
        var allotments = rule.PoolId == Pool.Id
            ? month.Sums.Allotments.Where(allotment => allotment.RuleId == rule.Id)
            : month.Sums.Plots.SelectMany(plot => plot.Allotments).Where(allotment => allotment.RuleId == rule.Id);

        decimal taken = 0, given = 0;

        foreach (var allotment in allotments)
        {
            taken += allotment.Taken;
            given += allotment.Given;
        }

        return (taken, given);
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
            _rules = await ruleService.GetPoolRulesAsync(Pool.Id, DisposalToken);
            StateHasChanged();
        });
    }
}