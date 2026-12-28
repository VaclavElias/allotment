namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that says what a record is, or several records at once, and can make a rule of it, as one change
/// of <see cref="ExplainingService"/>. Where the change was refused or left a record as it was, the dialog
/// stays open and says so. Whoever shows it takes it away when <see cref="OnClosed"/> is raised; the change
/// reaches the pages as <see cref="DataChange.Records"/>.
/// </summary>
public partial class ExplainDialog(ExplainingService explainingService, PlannedLineService lineService, PlotService plotService) : CancellableComponent
{
    private ModalDialog? _dialog;
    private List<LineSummary>? _lines;
    private List<PlotSummary>? _plots;
    private readonly Dictionary<int, decimal> _parts = [];
    private RecordExplanation _way;
    private int _lineId;
    private bool _makesRule;
    private string _ruleText = "";
    private readonly ChangeSend _save = new();

    /// <summary>
    /// The pool whose accounts the records are in.
    /// </summary>
    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    /// <summary>
    /// The records to explain, as <see cref="RecordQueries"/> gave them: at least one.
    /// </summary>
    [Parameter, EditorRequired]
    public required IReadOnlyList<RecordSummary> Records { get; set; }

    /// <summary>
    /// Raised where the save found that what the page shows is no longer so, changed meanwhile or gone:
    /// whoever shows the list reads it again behind the dialog.
    /// </summary>
    [Parameter]
    public EventCallback OnChangedMeanwhile { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    private RecordSummary First => Records[0];

    private bool IsOne => Records.Count == 1;

    private bool IsIn => Records.All(record => record.Amount > 0);

    private bool IsOut => Records.All(record => record.Amount < 0);

    private string Currency => First.Currency;

    private string Title => IsOne ? First.Description : Plural.Of(Records.Count, "record", "records");

    private string About => IsOne
        ? $"{First.Money} on {ScheduleText.Date(First.Date)}, in {First.BankAccountName}."
        : string.Join("; ", Records
            .GroupBy(record => record.Currency)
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

            if (IsOut && Records.Any(record => record.Explanation != RecordExplanation.None))
            {
                yield return RecordExplanation.None;
            }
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

    // How many of the records have a part in a plot the user may not change: how such a record is divided
    // is not the user's to change (D66), so the dialog says it before anything is chosen.
    private int Held => _plots is { } plots
        ? Records.Count(record => record.HasPartElsewhere || record.Shares.Any(share => !plots.Exists(plot => plot.Id == share.PlotId)))
        : 0;

    private string HeldText => IsOne
        ? ExplainingService.DivisionIsNotYours
        : $"{Plural.Of(Held, "record has", "records have")} a part in a plot that is not yours to change: how {(Held == 1 ? "it is" : "they are")} divided stays as it is.";

    // The values are taken once, so a parent that renders again does not undo what is being chosen.
    protected override async Task OnInitializedAsync()
    {
        _ruleText = RecordPattern.PhraseOf(First.Description);

        var lines = await lineService.GetPoolLinesAsync(Pool.Id, DisposalToken);
        var kind = IsIn ? PlannedLineKind.Income : PlannedLineKind.Commitment;

        // By their names, as the plots are: a line is looked for by what it is called.
        _lines = [.. lines
            .Where(line => line.IsOf(Pool.Id) && line.Kind == kind && (IsIn || IsOut))
            .OrderBy(line => line.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(line => line.Id)];

        // The pool's own plots first, then those of the user's other pools, each pool's by their names.
        var plots = await plotService.GetEditablePlotsAsync(DisposalToken);
        var named = plots.OrderBy(plot => plot.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(plot => plot.Id).ToList();
        _plots = [.. named.Where(plot => plot.PoolId == Pool.Id), .. named.Where(plot => plot.PoolId != Pool.Id)];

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

    private static string LineFalls(LineSummary line)
    {
        var text = ScheduleText.Of(line.Schedule);

        return text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];
    }

    // What one record is already, or else the line it looks like the payment of, or else plots, which is
    // what most money out is given to.
    private void StartFrom()
    {
        var said = IsOne ? First.Explanation : RecordExplanation.None;

        if (said == RecordExplanation.Line && First.Line is { } line)
        {
            _way = RecordExplanation.Line;
            _lineId = line.Id;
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

        if (IsOne && LineOffers.For(First.Date, First.Amount, Currency, (_lines ?? []).Select(known => known.Candidate)) is { } offer)
        {
            _way = RecordExplanation.Line;
            _lineId = offer.Line.Id;
            return;
        }

        _way = IsIn ? RecordExplanation.Income : RecordExplanation.Plots;
    }

    // The picker changed the parts in place: what the dialog says of them is worked out again.
    private void PartsChanged() => _save.Clear();

    private void Choose(RecordExplanation way)
    {
        _way = way;
        _save.Clear();
    }

    // A second Enter while the first is being stored explains nothing twice.
    private async Task SaveAsync()
    {
        if (!IsComplete) return;

        var said = _way switch
        {
            RecordExplanation.Line => ExplanationInput.Line(_lineId),
            RecordExplanation.Plots => ExplanationInput.Plots([.. _parts.Select(part => new RecordShareInput(part.Key, part.Value))]),
            _ => ExplanationInput.Of(_way)
        };

        if (CanMakeRule && _makesRule)
        {
            said = said with { RuleText = _ruleText };
        }

        // A change the user made takes no token: it is stored whatever page is shown by then.
        Task<ChangeResult> StoreAsync() => explainingService.ExplainAsync(Records.Select(record => record.Id).ToList(), said);

        // What was changed by somebody this page did not hear of is read again behind the dialog. What was
        // refused, or left a record as it was, is said, and the dialog stays with what was chosen.
        if (await _save.SendAsync(StoreAsync, () => OnChangedMeanwhile.InvokeAsync(), ChangeText.OfRecords))
        {
            await CloseAsync();
        }
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}