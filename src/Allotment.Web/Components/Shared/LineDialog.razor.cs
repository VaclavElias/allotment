using Allotment.Domain.Records;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that adds an income or a commitment to a pool, or changes one. A new line can be made of records
/// (<see cref="From"/>): it then starts with what they say, and once it is added the records are said to pay
/// it, or to be it, with a record rule for those that come after where one is asked for. Whoever shows it
/// takes it away when <see cref="OnClosed"/> is raised; the change reaches the pages as
/// <see cref="DataChange.Plan"/>.
/// </summary>
public partial class LineDialog(PlannedLineService lineService, PlotService plotService, RecordService recordService, RecordRuleService ruleService, TimeProvider timeProvider) : CancellableComponent
{
    // The value of the choice that asks for a number of months of its own.
    private const int OtherInterval = -1;

    private static readonly int[] _offeredIntervals = [0, 1, 3, 6, 12];

    private ModalDialog? _dialog;
    private List<Plot>? _plots;
    private readonly Dictionary<int, decimal> _parts = [];
    private string _name = "";
    private decimal? _amount;
    private string _currency = Currencies.Euro;
    private DateOnly _startsOn;
    private int _interval = 1;
    private int _otherInterval = 2;
    private DateOnly? _endsOn;
    private string? _error;
    private bool _isSaving;

    // For a line made of records: whether a rule is made for the records that come after, the words it
    // looks for, and the line once it is added, so that a second try after a refusal adds no second one.
    private bool _makesRule;
    private string _ruleText = "";
    private PlannedLine? _added;

    /// <summary>
    /// The pool the line is in.
    /// </summary>
    [Parameter, EditorRequired]
    public required Pool Pool { get; set; }

    [Parameter, EditorRequired]
    public PlannedLineKind Kind { get; set; }

    /// <summary>
    /// The line to change, as <see cref="PlannedLineService"/> gave it; null for a new one.
    /// </summary>
    [Parameter]
    public PlannedLine? Line { get; set; }

    /// <summary>
    /// The records a new line is made of, as <see cref="RecordService.GetRepeatsAsync"/> or
    /// <see cref="Repeats.Of"/> gave them, of an account of the pool; null for a line typed from nothing.
    /// </summary>
    [Parameter]
    public Repeat? From { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    private string Title => (Line is null, Kind) switch
    {
        (true, PlannedLineKind.Income) => "New income",
        (true, _) => "New commitment",
        (false, PlannedLineKind.Income) => "Income",
        _ => "Commitment"
    };

    // The amount the chosen plots share, which each plot's part is shown of, once one is typed.
    private decimal? SharedAmount => _amount is > 0 ? Currencies.Round(_amount.Value, _currency) : null;

    private IEnumerable<Plot> ChosenPlots => _plots?.Where(plot => _parts.ContainsKey(plot.Id)) ?? [];

    private int IntervalMonths => _interval == OtherInterval ? _otherInterval : _interval;

    private string FromText
    {
        get
        {
            if (From is not { } from) return "";

            var isIt = Kind == PlannedLineKind.Income ? "be it" : "pay it";

            return from.Records.Count == 1
                ? $"The record of {ScheduleText.Date(from.Records[0].Date)} is said to {isIt} once this is added."
                : $"The {Plural.Of(from.Records.Count, "record", "records")} it was seen with, from {ScheduleText.Date(from.Records[0].Date)} to {ScheduleText.Date(from.LastDate)}, are said to {isIt} once this is added.";
        }
    }

    private bool IsComplete =>
        !string.IsNullOrWhiteSpace(_name)
        && _amount > 0
        && IntervalMonths is >= 0 and <= PlannedLineService.MaxIntervalMonths
        && (Kind == PlannedLineKind.Income || _parts.Count > 0);

    // The values are taken once, so a parent that renders again does not undo what is being typed.
    protected override async Task OnInitializedAsync()
    {
        _currency = Pool.Currency;
        _startsOn = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);

        if (Line is null && From is { } from)
        {
            _name = from.Name;
            _amount = Currencies.Round(from.Amount, from.Currency);
            _currency = from.Currency;
            _startsOn = from.StartsOn;
            _interval = _offeredIntervals.Contains(from.IntervalMonths) ? from.IntervalMonths : OtherInterval;
            _otherInterval = _interval == OtherInterval ? from.IntervalMonths : _otherInterval;

            // What was seen several times is likely to come again; one record says nothing of the next.
            _ruleText = from.Words;
            _makesRule = from.Records.Count > 1 && from.Words.Length > 0;

            if (from.PlotId is { } plotId)
            {
                _parts[plotId] = 1;
            }
        }

        if (Line is { } line)
        {
            _name = line.Name;
            _amount = Currencies.Round(line.Amount, line.Currency);
            _currency = line.Currency;
            _startsOn = line.StartsOn;
            _endsOn = line.EndsOn;
            _interval = _offeredIntervals.Contains(line.IntervalMonths) ? line.IntervalMonths : OtherInterval;
            _otherInterval = _interval == OtherInterval ? line.IntervalMonths : _otherInterval;

            foreach (var share in line.Shares)
            {
                _parts[share.PlotId] = share.Parts;
            }
        }

        if (Kind != PlannedLineKind.Commitment) return;

        // The pool's own plots first, then those of the user's other pools.
        var plots = await plotService.GetEditablePlotsAsync(DisposalToken);
        _plots = [.. plots.Where(plot => plot.PoolId == Pool.Id), .. plots.Where(plot => plot.PoolId != Pool.Id)];

        // A share the user sees and may not change stays as it is, and is not offered here.
        foreach (var plotId in _parts.Keys.Where(plotId => !_plots.Any(plot => plot.Id == plotId)).ToList())
        {
            _parts.Remove(plotId);
        }
    }

    // The plots and their parts are PlotParts' to change, in place. The dialog is drawn again, since whether
    // it can be saved goes by them, and what the service refused before is not said of another choice.
    private void PartsChanged() => _error = null;

    // A second Enter while the first is being stored adds nothing.
    private async Task SaveAsync()
    {
        if (_isSaving || !IsComplete || _amount is not { } amount) return;

        _isSaving = true;
        _error = null;

        var input = new PlannedLineInput
        {
            Name = _name,
            Amount = amount,
            Currency = _currency,
            StartsOn = _startsOn,
            IntervalMonths = IntervalMonths,
            EndsOn = IntervalMonths == 0 ? null : _endsOn,
            Shares = [.. ChosenPlots.Select(plot => new PlannedShareInput(plot.Id, _parts[plot.Id]))]
        };

        try
        {
            if (Line is { } line)
            {
                await lineService.UpdateAsync(line.Id, input, DisposalToken);
            }
            else
            {
                _added ??= await lineService.CreateAsync(Pool.Id, Kind, input, DisposalToken);

                if (_added is { } added && From is { } from)
                {
                    await TakeRecordsAsync(added, from);
                }
            }
        }
        catch (ArgumentException exception)
        {
            // What the service refuses says what is wrong, such as a last date before the first.
            _error = RefusalText.Of(exception);
            _isSaving = false;
            return;
        }

        await CloseAsync();
    }

    // The records the line was made of are said to pay it, or to be it, and a rule says the same of those
    // that come after, where one is asked for.
    private async Task TakeRecordsAsync(PlannedLine added, Repeat from)
    {
        await recordService.ExplainAsync([.. from.Records.Select(record => record.Id)], ExplanationInput.Line(added.Id), DisposalToken);

        if (!_makesRule || string.IsNullOrWhiteSpace(_ruleText)) return;

        var rule = new RecordRuleInput
        {
            Contains = _ruleText,
            Direction = Kind == PlannedLineKind.Income ? RecordDirection.In : RecordDirection.Out,
            Explanation = RecordExplanation.Line,
            PlannedLineId = added.Id
        };

        await ruleService.CreateAsync(Pool.Id, rule, DisposalToken);
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}