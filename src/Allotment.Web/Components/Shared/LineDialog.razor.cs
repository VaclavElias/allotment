namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that adds an income or a commitment to a pool, or changes one. Whoever shows it takes it away
/// when <see cref="OnClosed"/> is raised; the change reaches the pages as <see cref="DataChange.Plan"/>.
/// </summary>
public partial class LineDialog(PlannedLineService lineService, PlotService plotService, TimeProvider timeProvider) : CancellableComponent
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

    [Parameter]
    public EventCallback OnClosed { get; set; }

    private string Title => (Line is null, Kind) switch
    {
        (true, PlannedLineKind.Income) => "New income",
        (true, _) => "New commitment",
        (false, PlannedLineKind.Income) => "Income",
        _ => "Commitment"
    };

    private IEnumerable<Plot> ChosenPlots => _plots?.Where(plot => _parts.ContainsKey(plot.Id)) ?? [];

    private int IntervalMonths => _interval == OtherInterval ? _otherInterval : _interval;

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

    private string PlotName(Plot plot) => plot.PoolId == Pool.Id ? plot.Name : $"{plot.Pool?.Name}: {plot.Name}";

    // The parts come with the four decimals of the database and are shown without the zeros.
    private string PartsText(Plot plot) => _parts[plot.Id].ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);

    private void Toggle(Plot plot)
    {
        if (!_parts.Remove(plot.Id))
        {
            _parts[plot.Id] = 1;
        }
    }

    // A box that is emptied or holds no number keeps the parts it had.
    private void SetParts(Plot plot, ChangeEventArgs change)
    {
        if (decimal.TryParse(change.Value?.ToString(), System.Globalization.CultureInfo.InvariantCulture, out var parts) && parts > 0)
        {
            _parts[plot.Id] = parts;
        }
    }

    // What each chosen plot pays, in the order the service works the shares out in, by the plots' ids.
    private Dictionary<int, decimal> ShareAmounts()
    {
        if (_amount is not > 0 || _parts.Count == 0) return [];

        var plotIds = _parts.Keys.Order().ToList();
        var amounts = Shares.Split(Currencies.Round(_amount.Value, _currency), [.. plotIds.Select(plotId => _parts[plotId])], _currency);

        return plotIds.Zip(amounts).ToDictionary(pair => pair.First, pair => pair.Second);
    }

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
                await lineService.CreateAsync(Pool.Id, Kind, input, DisposalToken);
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

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}