namespace Allotment.Web.Components.Shared;

/// <summary>
/// The rules of a pool that explain a record by its words, with their ties and with how many records each
/// explains, on the pool's page. It reads them in one go and changes them through
/// <see cref="RecordRuleService"/>, and loads them again whenever <see cref="ChangeNotifier"/> says a record
/// or a rule changed, or the plan or a plot, since a rule names the line or the plot it leads to.
/// </summary>
public partial class PoolRecordRules(RecordRuleService ruleService, ChangeNotifier changes) : CancellableComponent
{
    // How many ties between rules the warning spells out: the rest are counted.
    private const int MostTiesShown = 5;

    private const string CountTitle = "The records with these words that are explained as the rule says";

    private readonly LatestRequest _loads = new();
    private List<RecordRuleSummary>? _rules;
    private IReadOnlyList<RuleTie> _ties = [];
    private int _loadedPoolId;
    private int? _deletingId;
    private int? _editingId;
    private string? _error;

    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    private string TiesText => $"{Plural.Sentence(Plural.Of(_ties.Count, "pair of rules finds", "pairs of rules find"))} the same record by phrases as long as each other's, and the rule that was made first takes it. Make the phrase of the rule that should win longer, or take the phrase out of the other.";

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

    // Where a rule leads comes first in the order: the lines and the plots by their names, then what is income
    // and what is a transfer. The rules of one place stay in the order of their words, as the service gives them.
    private static int PlaceOrder(RecordRuleSummary rule) => rule.Explanation switch
    {
        RecordExplanation.Line or RecordExplanation.Plots => 0,
        RecordExplanation.Income => 1,
        _ => 2
    };

    // The rules, their counts and their ties come in one answer. Two notices of one change ask once, and
    // an answer that another load overtook is dropped (D58).
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var list = await ruleService.GetPoolRulesAsync(_loadedPoolId, DisposalToken);

        if (!_loads.IsLatest(request)) return;

        _rules = [.. list.Rules.OrderBy(PlaceOrder).ThenBy(RecordRuleText.LeadsTo, StringComparer.CurrentCultureIgnoreCase)];
        _ties = list.Ties;
    }

    // Where a rule of a tie leads, by the rule's id.
    private string LeadsTo(int ruleId) => _rules?.Find(rule => rule.Id == ruleId) is { } rule ? RecordRuleText.LeadsTo(rule) : "a rule";

    private void Edit(int ruleId)
    {
        _editingId = ruleId;
        _deletingId = null;
        _error = null;
    }

    private void StopEditing()
    {
        _editingId = null;
        _error = null;
    }

    // A phrase another rule of the pool has already is refused, and the box stays open with what the
    // service said. A change the user made takes no token: it is stored whatever page is shown by then.
    private async Task SetTextAsync(int ruleId, string words)
    {
        var result = await ruleService.SetTextAsync(ruleId, words);

        _error = ChangeText.Of(result);

        if (_error is null) StopEditing();
    }

    // A rule that was gone already, by a change this window did not hear of, brings no notice: the rules are
    // read again.
    private async Task DeleteAsync(int ruleId)
    {
        var result = await ruleService.DeleteAsync(ruleId);
        _deletingId = null;

        if (ChangeText.IsBehind(result))
        {
            await LoadAsync();
        }
    }

    // A record or a rule changed, or a planned line or a plot that a rule names, of this pool or of one that
    // is not said (D54): the event comes from that code, so go back through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        if (!notice.IsAny(DataChange.Records, DataChange.Plan, DataChange.Plots) || !notice.MayConcern(_loadedPoolId)) return;

        InvokeFromOutside(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }
}