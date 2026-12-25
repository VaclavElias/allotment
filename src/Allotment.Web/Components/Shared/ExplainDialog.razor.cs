using Allotment.Domain.Records;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that says what a record is, or several records at once, and can make a rule of it. Whoever shows
/// it takes it away when <see cref="OnClosed"/> is raised; the change reaches the pages as
/// <see cref="DataChange.Records"/>.
/// </summary>
public partial class ExplainDialog(RecordService recordService, RecordRuleService ruleService, PlannedLineService lineService, PlotService plotService) : CancellableComponent
{
    private ModalDialog? _dialog;
    private List<PlannedLine>? _lines;
    private List<Plot>? _plots;
    private readonly Dictionary<int, decimal> _parts = [];
    private RecordExplanation _way;
    private int _lineId;
    private bool _makesRule;
    private string _ruleText = "";
    private string? _error;
    private bool _isSaving;

    /// <summary>
    /// The pool whose accounts the records are in.
    /// </summary>
    [Parameter, EditorRequired]
    public required Pool Pool { get; set; }

    /// <summary>
    /// The records to explain, as <see cref="RecordService"/> gave them: at least one.
    /// </summary>
    [Parameter, EditorRequired]
    public required IReadOnlyList<Record> Records { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    private Record First => Records[0];

    private bool IsOne => Records.Count == 1;

    private bool IsIn => Records.All(record => record.Amount > 0);

    private bool IsOut => Records.All(record => record.Amount < 0);

    private string Currency => First.Account?.Currency ?? Pool.Currency;

    private string Title => IsOne ? First.Description : Plural.Of(Records.Count, "record", "records");

    private string About => IsOne
        ? $"{new Money(First.Amount, Currency)} on {ScheduleText.Date(First.Date)}, in {First.Account?.Name}."
        : string.Join("; ", Records
            .GroupBy(record => record.Account?.Currency ?? Pool.Currency)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new Money(group.Sum(record => record.Amount), group.Key).ToString())) + " together.";

    // The ways that fit: a line where the records all go one way, income for money in only, and nothing
    // where something was said that can be taken back.
    private IEnumerable<RecordExplanation> Ways
    {
        get
        {
            if (IsIn) yield return RecordExplanation.Income;

            if (IsIn || IsOut) yield return RecordExplanation.Line;

            yield return RecordExplanation.Plots;
            yield return RecordExplanation.Transfer;

            if (IsOut && Records.Any(record => record.Explanation != RecordExplanation.None)) yield return RecordExplanation.None;
        }
    }

    // The amount whose shares are shown beside the parts: one record's, since several have several.
    private decimal? SharedAmount => IsOne ? First.Amount : null;

    // A rule is made from one record, and leads to one line, to one plot or to a transfer.
    private bool CanMakeRule => IsOne && _way switch
    {
        RecordExplanation.Line => _lineId != 0,
        RecordExplanation.Plots => _parts.Count == 1,
        RecordExplanation.Transfer => true,
        _ => false
    };

    private bool IsComplete => _way switch
    {
        RecordExplanation.Line => _lineId != 0,
        RecordExplanation.Plots => _parts.Count > 0,
        _ => true
    } && (!CanMakeRule || !_makesRule || !string.IsNullOrWhiteSpace(_ruleText));

    // The values are taken once, so a parent that renders again does not undo what is being chosen.
    protected override async Task OnInitializedAsync()
    {
        _ruleText = RecordPattern.PhraseOf(First.Description);

        var lines = await lineService.GetPoolLinesAsync(Pool.Id, DisposalToken);
        var kind = IsIn ? PlannedLineKind.Income : PlannedLineKind.Commitment;
        var paid = Math.Abs(First.Amount);

        _lines = [.. lines
            .Where(line => line.PoolId == Pool.Id && line.Kind == kind && (IsIn || IsOut))
            .OrderBy(line => line.Currency == Currency ? Math.Abs(line.Amount - paid) : decimal.MaxValue)
            .ThenBy(line => line.Name)];

        // The pool's own plots first, then those of the user's other pools.
        var plots = await plotService.GetEditablePlotsAsync(DisposalToken);
        _plots = [.. plots.Where(plot => plot.PoolId == Pool.Id), .. plots.Where(plot => plot.PoolId != Pool.Id)];

        StartFrom();
    }

    private static string WayName(RecordExplanation way) => way switch
    {
        RecordExplanation.Line => "A planned line",
        RecordExplanation.Plots => "Plots",
        RecordExplanation.Income => "Income",
        RecordExplanation.Transfer => "A transfer",
        _ => "Not explained"
    };

    private static string LineFalls(PlannedLine line)
    {
        var text = ScheduleText.Of(line);

        return text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];
    }

    // What one record is already, or else the line it looks like the payment of, or else plots, which is
    // what most money out is given to.
    private void StartFrom()
    {
        var said = IsOne ? First.Explanation : RecordExplanation.None;

        if (said == RecordExplanation.Line && First.PlannedLineId is { } lineId)
        {
            _way = RecordExplanation.Line;
            _lineId = lineId;
            return;
        }

        if (said == RecordExplanation.Plots)
        {
            _way = RecordExplanation.Plots;

            foreach (var share in First.Shares.Where(share => _plots?.Any(plot => plot.Id == share.PlotId) == true))
            {
                _parts[share.PlotId] = share.Parts;
            }

            return;
        }

        if (said == RecordExplanation.Transfer)
        {
            _way = RecordExplanation.Transfer;
            return;
        }

        if (IsOne && LineOffers.For(First.Date, First.Amount, Currency, _lines ?? []) is { } offer)
        {
            _way = RecordExplanation.Line;
            _lineId = offer.Line.Id;
            return;
        }

        _way = IsIn ? RecordExplanation.Income : RecordExplanation.Plots;
    }

    // The picker changed the parts in place: what the dialog says of them is worked out again.
    private void PartsChanged() => _error = null;

    private void Choose(RecordExplanation way)
    {
        _way = way;
        _error = null;
    }

    // A second Enter while the first is being stored explains nothing twice.
    private async Task SaveAsync()
    {
        if (_isSaving || !IsComplete) return;

        _isSaving = true;
        _error = null;

        var said = _way switch
        {
            RecordExplanation.Line => ExplanationInput.Line(_lineId),
            RecordExplanation.Plots => ExplanationInput.Plots([.. _parts.Select(part => new RecordShareInput(part.Key, part.Value))]),
            _ => ExplanationInput.Of(_way)
        };

        try
        {
            await recordService.ExplainAsync([.. Records.Select(record => record.Id)], said, DisposalToken);

            if (CanMakeRule && _makesRule)
            {
                await ruleService.CreateAsync(Pool.Id, new RecordRuleInput
                {
                    Contains = _ruleText,
                    Direction = IsIn ? RecordDirection.In : RecordDirection.Out,
                    Explanation = _way,
                    PlannedLineId = _way == RecordExplanation.Line ? _lineId : null,
                    PlotId = _way == RecordExplanation.Plots ? _parts.Keys.Single() : null
                }, DisposalToken);
            }
        }
        catch (ArgumentException exception)
        {
            // What the service refuses says what is wrong, such as a rule's text that is too long.
            _error = RefusalText.Of(exception);
            _isSaving = false;
            return;
        }

        await CloseAsync();
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}