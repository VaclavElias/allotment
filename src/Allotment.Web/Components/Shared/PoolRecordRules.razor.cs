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
    public required Pool Pool { get; set; }

    private string TiesText => $"{Sentence(Plural.Of(_ties.Count, "pair of rules finds", "pairs of rules find"))} the same record by phrases as long as each other's, and the rule that was made first takes it. Make the phrase of the rule that should win longer, or take the phrase out of the other.";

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

    // A count in words starts a sentence here: "One pair", not "one pair".
    private static string Sentence(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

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

    // A phrase another rule of the pool has already is refused, and the box stays open with what the service said.
    private async Task SetTextAsync(int ruleId, string words)
    {
        try
        {
            await ruleService.SetTextAsync(ruleId, words, DisposalToken);
            StopEditing();
        }
        catch (ArgumentException exception)
        {
            _error = RefusalText.Of(exception);
        }
    }

    private async Task DeleteAsync(int ruleId)
    {
        await ruleService.DeleteAsync(ruleId, DisposalToken);
        _deletingId = null;
    }

    // A record or a rule changed, or a planned line or a plot that a rule names: the event comes from that
    // code, so go back through the renderer.
    private void OnChanged(DataChange change)
    {
        if (change is not (DataChange.Records or DataChange.Plan or DataChange.Plots)) return;

        _ = InvokeAsync(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }
}