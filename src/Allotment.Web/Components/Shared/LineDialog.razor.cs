namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that adds an income or a commitment to a pool, or changes one. A new line can be made of records
/// (<see cref="From"/>): it then starts with what they say, and the line, the records that pay it or are it
/// and the record rule for those that come after, where one is asked for, are one change of
/// <see cref="ExplainingService"/>, which is refused as a whole where a record is no longer as it was seen.
/// A line that is changed is saved by the version it was opened with (Q36): where the line has moved
/// since, nothing is stored, the dialog says so and stays with what was typed, and
/// <see cref="OnChangedMeanwhile"/> lets whoever shows the lines read them again. Whoever shows it takes it
/// away when <see cref="OnClosed"/> is raised; the change reaches the pages as <see cref="DataChange.Plan"/>.
/// </summary>
public partial class LineDialog(PlannedLineService lineService, PlotService plotService, ExplainingService explainingService, Today today) : CancellableComponent
{
    // The value of the choice that asks for a number of months of its own.
    private const int OtherInterval = -1;

    private static readonly int[] _offeredIntervals = [0, 1, 3, 6, 12];

    private ModalDialog? _dialog;
    private List<PlotSummary>? _plots;
    private readonly Dictionary<int, decimal> _parts = [];
    private string _name = "";
    private decimal? _amount;
    private string _currency = Currencies.Euro;
    private DateOnly _startsOn;
    private int _interval = 1;
    private int _otherInterval = 2;
    private DateOnly? _endsOn;
    private byte[] _version = [];
    private string? _error;
    private bool _isSaving;

    // For a line made of records: whether a rule is made for the records that come after, and the words it
    // looks for.
    private bool _makesRule;
    private string _ruleText = "";

    /// <summary>
    /// The pool the line is in.
    /// </summary>
    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    [Parameter, EditorRequired]
    public PlannedLineKind Kind { get; set; }

    /// <summary>
    /// The line to change, as <see cref="PlannedLineService"/> gave it; null for a new one.
    /// </summary>
    [Parameter]
    public LineSummary? Line { get; set; }

    /// <summary>
    /// The records a new line is made of, as <see cref="RecordQueries.GetRepeatsAsync"/> or
    /// <see cref="Repeats.Of"/> gave them, of an account of the pool; null for a line typed from nothing.
    /// </summary>
    [Parameter]
    public Repeat? From { get; set; }

    /// <summary>
    /// Raised when a save found the line changed or gone since the dialog was opened: the list behind is
    /// read again, so that it shows the line as it is once the dialog is closed.
    /// </summary>
    [Parameter]
    public EventCallback OnChangedMeanwhile { get; set; }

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

    private IEnumerable<PlotSummary> ChosenPlots => _plots?.Where(plot => _parts.ContainsKey(plot.Id)) ?? [];

    // A part of the line goes out of a plot the user may not change, one of a pool the user has no access to
    // among them: how the line is divided is then not the user's to change (Q46). The dialog says so in the
    // place of the plots, and sends the parts it was opened with, as the save asks.
    private bool IsDivisionHeld => Line is { } line && _plots is { } plots
        && (line.HasPartElsewhere || line.Parts.Any(part => !plots.Exists(plot => plot.Id == part.PlotId)));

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
        _startsOn = today.Date;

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
            _amount = Currencies.Round(line.Amount.Amount, line.Amount.Currency);
            _currency = line.Amount.Currency;
            _startsOn = line.Schedule.StartsOn;
            _endsOn = line.Schedule.EndsOn;
            _interval = _offeredIntervals.Contains(line.Schedule.IntervalMonths) ? line.Schedule.IntervalMonths : OtherInterval;
            _otherInterval = _interval == OtherInterval ? line.Schedule.IntervalMonths : _otherInterval;

            // The version too is taken once: a list read again behind the dialog hands it the line as it is
            // by then, and what was typed here was typed over the line as it was.
            _version = line.Version;

            foreach (var part in line.Parts)
            {
                _parts[part.PlotId] = part.Parts;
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

        // A change the user made takes no token: it is stored whatever page is shown by then.
        try
        {
            if (Line is { } line)
            {
                var result = await lineService.UpdateAsync(line.Id, input, _version);
                _error = ChangeText.Of(result);

                if (result.Outcome is ChangeOutcome.ChangedMeanwhile or ChangeOutcome.Gone) await OnChangedMeanwhile.InvokeAsync();
            }
            else if (From is { } from)
            {
                _error = ChangeText.Of(await PlanAsync(input, from));
            }
            else
            {
                await lineService.CreateAsync(Pool.Id, Kind, input);
            }
        }
        catch (ArgumentException exception)
        {
            // What the line's service refuses of a new line says what is wrong, such as a last date before the first.
            _error = RefusalText.Of(exception);
        }

        // What was refused is said, and the dialog stays with what was typed.
        if (_error is not null)
        {
            _isSaving = false;
            return;
        }

        await CloseAsync();
    }

    // The line, the records it was made of, which pay it or are it, and the rule that says the same of those
    // that come after, where one is asked for: one change, which leaves nothing behind where it is refused.
    private Task<ChangeResult> PlanAsync(PlannedLineInput line, Repeat from) => explainingService.PlanAsync(Pool.Id, new PlanInput
    {
        Kind = Kind,
        Line = line,
        Records = from.Records,
        RuleText = _makesRule && !string.IsNullOrWhiteSpace(_ruleText) ? _ruleText : null
    });

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}