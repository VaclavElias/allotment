namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that adds an allotment rule to a pool, or changes one. Whoever shows it takes it away when
/// <see cref="OnClosed"/> is raised; the change reaches the pages as <see cref="DataChange.Plan"/>.
/// </summary>
public partial class RuleDialog(AllotmentRuleService ruleService, PlotService plotService, TimeProvider timeProvider) : CancellableComponent
{
    private static readonly AllotmentRuleKind[] _kinds = [AllotmentRuleKind.Needs, AllotmentRuleKind.Fixed, AllotmentRuleKind.Percentage, AllotmentRuleKind.Target];

    private ModalDialog? _dialog;
    private List<Plot>? _plots;
    private int _plotId;
    private AllotmentRuleKind _kind = AllotmentRuleKind.Needs;
    private decimal? _amount;
    private string _currency = Currencies.Euro;
    private decimal? _percentage;
    private DateOnly _from;
    private DateOnly? _until;
    private string? _error;
    private bool _isSaving;

    /// <summary>
    /// The pool the rule takes from.
    /// </summary>
    [Parameter, EditorRequired]
    public required Pool Pool { get; set; }

    /// <summary>
    /// The rule to change, as <see cref="AllotmentRuleService"/> gave it; null for a new one.
    /// </summary>
    [Parameter]
    public AllotmentRule? Rule { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    private string Title => Rule is null ? "New allotment" : "Allotment";

    private Plot? ChosenPlot => _plots?.Find(plot => plot.Id == _plotId);

    private string Explanation => _kind switch
    {
        AllotmentRuleKind.Needs => "Every commitment that goes out of the plot is spread evenly over its interval: a bill of 120 a year asks for 10 a month.",
        AllotmentRuleKind.Fixed => "The same amount every month, whatever comes in.",
        AllotmentRuleKind.Percentage => "A part of what comes into the pool in that month: nothing in a month with no income.",
        _ when ChosenPlot is { Target: null } => "What is still missing, divided by the months left. This plot has no target yet, so the rule gives nothing until it has one.",
        _ => "What is still missing of the plot's target, divided by the months left, counted again each month."
    };

    private bool IsComplete => ChosenPlot is not null && _kind switch
    {
        AllotmentRuleKind.Fixed => _amount > 0,
        AllotmentRuleKind.Percentage => _percentage is > 0 and <= 100,
        _ => true
    };

    // The values are taken once, so a parent that renders again does not undo what is being typed.
    protected override async Task OnInitializedAsync()
    {
        _currency = Pool.Currency;
        _from = Month.Of(DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime)).FirstDay;

        if (Rule is { } rule)
        {
            _plotId = rule.PlotId;
            _kind = rule.Kind;
            _currency = rule.Currency ?? Pool.Currency;
            _amount = rule.Amount is { } amount ? Currencies.Round(amount, _currency) : null;
            _percentage = rule.Percentage is { } percentage ? decimal.Parse(percentage.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture) : null;
            _from = rule.FromMonth.FirstDay;
            _until = rule.UntilMonth?.FirstDay;
        }

        // The pool's own plots first, then those of the user's other pools.
        var plots = await plotService.GetEditablePlotsAsync(DisposalToken);
        _plots = [.. plots.Where(plot => plot.PoolId == Pool.Id), .. plots.Where(plot => plot.PoolId != Pool.Id)];

        // A rule keeps a plot the user may not change, which is then the one plot offered beside the others.
        if (Rule?.Plot is { } current && !_plots.Exists(plot => plot.Id == current.Id))
        {
            _plots.Insert(0, current);
        }

        if (Rule is null && _plots.Count > 0)
        {
            _plotId = _plots[0].Id;
        }
    }

    private string PlotName(Plot plot) => plot.PoolId == Pool.Id || plot.Pool is null ? plot.Name : $"{plot.Pool.Name}: {plot.Name}";

    // A second Enter while the first is being stored adds nothing.
    private async Task SaveAsync()
    {
        if (_isSaving || !IsComplete) return;

        _isSaving = true;
        _error = null;

        var input = new AllotmentRuleInput
        {
            PlotId = _plotId,
            Kind = _kind,
            Amount = _amount,
            Currency = _currency,
            Percentage = _percentage,
            FromMonth = Month.Of(_from),
            UntilMonth = _until is { } until ? Month.Of(until) : null
        };

        try
        {
            if (Rule is { } rule)
            {
                await ruleService.UpdateAsync(rule.Id, input, DisposalToken);
            }
            else
            {
                await ruleService.CreateAsync(Pool.Id, input, DisposalToken);
            }
        }
        catch (ArgumentException exception)
        {
            // What the service refuses says what is wrong, such as a second rule for a plot's needs.
            _error = RefusalText.Of(exception);
            _isSaving = false;
            return;
        }

        await CloseAsync();
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}