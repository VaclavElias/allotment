namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that adds an allotment rule to a pool, or changes one. A rule that gives to a plot the user may
/// not change keeps it, as a choice beside the plots the user may give to: by its name where the user sees
/// it, and as "a plot of another pool" where the user has no access to its pool (D66). Where a save finds the
/// rule gone, <see cref="OnChangedMeanwhile"/> lets whoever shows the rules read them again. Whoever shows it
/// takes it away when <see cref="OnClosed"/> is raised; the change reaches the pages as
/// <see cref="DataChange.Plan"/>.
/// </summary>
public partial class RuleDialog(AllotmentRuleService ruleService, PlotService plotService, Today today) : CancellableComponent
{
    // The value of the choice that leaves the rule with the plot it has.
    private const int KeptPlot = 0;

    private static readonly AllotmentRuleKind[] _kinds = [AllotmentRuleKind.Needs, AllotmentRuleKind.Fixed, AllotmentRuleKind.Percentage, AllotmentRuleKind.Target];

    private ModalDialog? _dialog;
    private List<PlotSummary>? _plots;
    private int _plotId;

    // What the choice of the plot the rule has is called; null where that plot is among the plots, and for a new rule.
    private string? _keptName;
    private AllotmentRuleKind _kind = AllotmentRuleKind.Needs;
    private decimal? _amount;
    private string _currency = Currencies.Euro;
    private decimal? _percentage;
    private DateOnly _from;
    private DateOnly? _until;
    private readonly ChangeSend _save = new();

    /// <summary>
    /// The pool the rule takes from.
    /// </summary>
    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    /// <summary>
    /// The rule to change, as <see cref="AllotmentRuleService"/> gave it; null for a new one.
    /// </summary>
    [Parameter]
    public RuleSummary? Rule { get; set; }

    /// <summary>
    /// Raised when a save found the rule, its pool or its plot gone since the dialog was opened: the list
    /// behind is read again, so that it shows what is there once the dialog is closed.
    /// </summary>
    [Parameter]
    public EventCallback OnChangedMeanwhile { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    private string Title => Rule is null ? "New allotment" : "Allotment";

    private PlotSummary? ChosenPlot => _plots?.Find(plot => plot.Id == _plotId);

    private string Explanation => _kind switch
    {
        AllotmentRuleKind.Needs => "Every commitment that goes out of the plot is spread evenly over its interval: a bill of 120 a year asks for 10 a month.",
        AllotmentRuleKind.Fixed => "The same amount every month, whatever comes in.",
        AllotmentRuleKind.Percentage => "A part of what comes into the pool in that month: nothing in a month with no income.",
        _ when ChosenPlot is { Target: null } => "What is still missing, divided by the months left. This plot has no target yet, so the rule gives nothing until it has one.",
        _ => "What is still missing of the plot's target, divided by the months left, counted again each month."
    };

    private bool IsComplete => (ChosenPlot is not null || (_plotId == KeptPlot && _keptName is not null)) && _kind switch
    {
        AllotmentRuleKind.Fixed => _amount > 0,
        AllotmentRuleKind.Percentage => _percentage is > 0 and <= 100,
        _ => true
    };

    // The values are taken once, so a parent that renders again does not undo what is being typed.
    protected override async Task OnInitializedAsync()
    {
        _currency = Pool.Currency;
        _from = today.Month.FirstDay;

        if (Rule?.Formula is { } formula)
        {
            _kind = formula.Kind;
            _currency = formula.Amount?.Currency ?? Pool.Currency;
            _amount = formula.Amount is { } amount ? Currencies.Round(amount.Amount, _currency) : null;
            _percentage = formula.Percentage is { } percentage ? decimal.Parse(percentage.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture) : null;
            _from = formula.From.FirstDay;
            _until = formula.Until?.FirstDay;
        }

        // The pool's own plots first, then those of the user's other pools.
        var plots = await plotService.GetEditablePlotsAsync(DisposalToken);
        _plots = [.. plots.Where(plot => plot.PoolId == Pool.Id), .. plots.Where(plot => plot.PoolId != Pool.Id)];

        if (Rule is null)
        {
            _plotId = _plots.Count > 0 ? _plots[0].Id : KeptPlot;
        }
        else if (Rule.Plot is { } current && _plots.Exists(plot => plot.Id == current.Id))
        {
            _plotId = current.Id;
        }
        else
        {
            // A rule keeps a plot the user may not change, which is then the one choice beside the others.
            _plotId = KeptPlot;
            _keptName = Rule.Plot?.NameIn(Pool.Id) ?? "A plot of another pool";
        }
    }

    private string PlotName(PlotSummary plot) => plot.Named.NameIn(Pool.Id);

    // A second Enter while the first is being stored adds nothing.
    private async Task SaveAsync()
    {
        if (!IsComplete) return;

        var input = new AllotmentRuleInput
        {
            PlotId = _plotId == KeptPlot ? null : _plotId,
            Kind = _kind,
            Amount = _amount,
            Currency = _currency,
            Percentage = _percentage,
            FromMonth = Month.Of(_from),
            UntilMonth = _until is { } until ? Month.Of(until) : null
        };

        // A change the user made takes no token: it is stored whatever page is shown by then. What was refused
        // is said, such as a second rule for a plot's needs, and the dialog stays with what was typed.
        if (await _save.SendAsync(() => Rule is { } rule ? ruleService.UpdateAsync(rule.Id, input) : ruleService.CreateAsync(Pool.Id, input), () => OnChangedMeanwhile.InvokeAsync()))
        {
            await CloseAsync();
        }
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}