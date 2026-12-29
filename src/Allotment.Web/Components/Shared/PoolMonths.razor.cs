namespace Allotment.Web.Components.Shared;

/// <summary>
/// The months ahead of a pool, on its page. The page loads the projection and hands it over, anew after every
/// change, in the pool's currency or in the one the page shows it in, and is told when another length is picked.
/// </summary>
public partial class PoolMonths
{
    private static readonly (int Months, string Text)[] _lengths = [(6, "6 months"), (12, "12 months"), (24, "2 years"), (36, "3 years"), (60, "5 years")];

    // The cell that was pressed last: the guide under the table is about its month and its plot.
    private readonly GuidePick _pick = new();
    private int _shown;
    private bool _isStartingAgain;
    private bool _showsGuide = true;

    // What the months say taken together, worked out once for the projection that is shown.
    private PoolMonthsTotals? _totals;

    [Parameter, EditorRequired]
    public required PoolProjection Projection { get; set; }

    /// <summary>
    /// How many months were asked for, which the box that picks the length shows.
    /// </summary>
    [Parameter]
    public int Months { get; set; } = ProjectionQueries.DefaultMonths;

    [Parameter]
    public EventCallback<int> OnMonths { get; set; }

    /// <summary>
    /// The user may change the pool, and its plan has started: there is something to start again.
    /// </summary>
    [Parameter]
    public bool CanStartAgain { get; set; }

    /// <summary>
    /// What stands at the start of the bar above the table: the switch between the plan and the records.
    /// </summary>
    [Parameter]
    public RenderFragment? Lead { get; set; }

    private PoolSummary Pool => Projection.Pool;

    private PoolMonthsTotals Totals => _totals ??= new PoolMonthsTotals(Projection);

    // What an address takes so that the pool it leads to is shown in the same currency: nothing for the pool's own.
    private string? ShownIn => Projection.IsConverted ? Projection.Currency : null;

    // The guide is about the month of the cell that was pressed last, and until one is, about the month the
    // narrow table shows, which is the first on a wide screen.
    private MonthsGuide Guide
    {
        get
        {
            var picked = _pick.Month is { } month ? Projection.Months.ToList().FindIndex(shown => shown.Month == month) : -1;

            return new MonthsGuide(Projection, Totals, picked < 0 ? _shown : picked, _pick.PlotId);
        }
    }

    // A shorter length can leave the month that was shown behind, and other months have other totals.
    protected override void OnParametersSet()
    {
        _shown = Math.Clamp(_shown, 0, Math.Max(0, Projection.Months.Count - 1));
        _totals = null;
    }

    // Below md another month is shown, and the guide goes with it.
    private void Step(int by)
    {
        _shown += by;
        _pick.ForgetMonth();
    }

    private async Task ChangeLengthAsync(ChangeEventArgs change)
    {
        if (!int.TryParse(change.Value?.ToString(), out var months)) return;

        await OnMonths.InvokeAsync(months);
    }

    // Below md every month but the one shown is left out.
    private string? Narrow(int index) => index == _shown ? null : "d-none md:d-table-cell";

    private string Amount(decimal amount) => new Money(amount, Projection.Currency).AmountText;

    // What a plot holds at the end of a month; nothing held is left empty, and keeps the line's height.
    private string Held(decimal amount) => amount == 0 ? "\u00A0" : Amount(amount);

    // An amount that came in, with a plus, or went out, with a minus; nothing keeps the line's height.
    private string Signed(char sign, decimal amount) => amount == 0 ? "\u00A0" : $"{sign}{Amount(amount)}";

    // What a month left or took, with its sign; nothing keeps the line's height.
    private string Change(decimal amount) => amount < 0 ? $"-{Amount(-amount)}" : amount > 0 ? $"+{Amount(amount)}" : "\u00A0";

    // What another pool was given over the months shown, in its own currency and in brackets, where there is
    // that to say; nothing keeps the line's height.
    private string GivenInItsOwn(NamedPool? other) => Totals.GivenInItsOwn(other) is { } given ? $"({given})" : "\u00A0";

    // What came in and what went out in a month; a month in which nothing moved keeps the line's height.
    private string Flow(decimal cameIn, decimal wentOut)
    {
        if (cameIn == 0 && wentOut == 0) return "\u00A0";

        var parts = new List<string>(2);

        if (cameIn != 0)
        {
            parts.Add(Signed('+', cameIn));
        }

        if (wentOut != 0)
        {
            parts.Add(Signed('-', wentOut));
        }

        return string.Join(' ', parts);
    }
}