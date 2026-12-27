namespace Allotment.Web.Components.Shared;

/// <summary>
/// The months ahead of a pool, on its page. The page loads the projection and hands it over, anew after every
/// change, in the pool's currency or in the one the page shows it in, and is told when another length is picked.
/// </summary>
public partial class PoolMonths
{
    private static readonly (int Months, string Text)[] _lengths = [(6, "6 months"), (12, "12 months"), (24, "2 years"), (36, "3 years"), (60, "5 years")];

    private int _shown;
    private bool _isStartingAgain;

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

    // A pool with no plot and nothing coming in has no months worth a table.
    private bool IsEmpty => Pool.Plots.Count == 0 && Projection.Months.All(month => month.Sums.Income == 0);

    // The other pools the allotments give to in the months shown, in the order the user's pools come in, and
    // last, as null, the pools the user has no access to, which are one row with no name (D66).
    private List<NamedPool?> PoolsGivenTo =>
    [
        .. Projection.OtherPools.Where(other => IsGiven(other.Id)),
        .. IsGiven(null) ? new NamedPool?[] { null } : []
    ];

    // What an address takes so that the pool it leads to is shown in the same currency: nothing for the pool's own.
    private string ShownIn => Projection.IsConverted ? $"?in={Projection.Currency}" : "";

    // What is not allotted at the end of the last month shown, which the total says.
    private decimal LastRemainder => Projection.Months.Count == 0 ? 0 : Projection.Months[^1].Sums.Remainder;

    // The first month that ends with more allotted than there is.
    private Monthly<ProjectedPool>? FirstShortMonth => Projection.Months.FirstOrDefault(month => month.Sums.Remainder < 0);

    // A shorter length can leave the month that was shown behind.
    protected override void OnParametersSet() => _shown = Math.Clamp(_shown, 0, Math.Max(0, Projection.Months.Count - 1));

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

    // What a plot was allotted and what went out of it over the months shown, those before it starts left out.
    private (decimal CameIn, decimal WentOut) TotalOf(int plotId)
    {
        decimal cameIn = 0, wentOut = 0;

        foreach (var month in Projection.Months)
        {
            if (month.Sums.Of(plotId) is not { } sums) continue;

            cameIn += sums.Received;
            wentOut += sums.Spent;
        }

        return (cameIn, wentOut);
    }

    private bool IsGiven(int? poolId) => Projection.Months.Any(month => month.Sums.GivenTo(poolId).Taken != 0);

    // What another pool was given over the months shown, in its own currency and in brackets, where that is
    // another than the one the table is in; nothing keeps the line's height. Of a pool the user has no access
    // to, only what left this one is said.
    private string GivenInItsOwn(NamedPool? other) => other is null || other.Currency == Projection.Currency || Projection.IsConverted
        ? "\u00A0"
        : $"({new Money(Projection.Months.Sum(month => month.Sums.GivenTo(other.Id).Given), other.Currency)})";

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