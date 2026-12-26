using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// The overview: a card for each pool the signed-in user sees, with the current month's sums, one for their
/// total in the summary currency, which is picked here, and the months ahead of all of them together. A user
/// with no pool is asked for the first one. The sums are the projection service's, and are asked for again
/// after every change; which of them are shown, and in what order, is <see cref="OverviewFigure"/>'s.
/// </summary>
public partial class Overview(ProjectionService projectionService, UserSettingsService settingsService, ChangeNotifier changes) : CancellableComponent
{
    private OverviewProjection? _overview;
    private int _picks;
    private bool _isAddingPool;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    private Month Now => projectionService.CurrentMonth;

    private string[] PoolCurrencies => _overview is null ? [] : [.. _overview.Pools.Select(pool => pool.Pool.Currency).Distinct().Order(StringComparer.Ordinal)];

    private IEnumerable<string> OtherCurrencies => Currencies.Codes.Except(PoolCurrencies);

    private bool HasOtherCurrency => _overview is not null && _overview.Pools.Any(pool => pool.Pool.Currency != _overview.Currency);

    private string RatesUsed => _overview is null ? "" : RateText.Of(_overview.Rates, PoolCurrencies, _overview.Currency);

    protected override async Task OnInitializedAsync()
    {
        changes.Changed += OnChanged;

        _overview = await projectionService.GetOverviewAsync(token: DisposalToken);
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    // Below md the table shows only the sums that say where the plan stands, so it has room.
    private static string? Narrow(OverviewFigure figure) => figure.IsWide ? "d-none md:d-table-cell" : null;

    // Why a pool's card has no sums: its plan starts later, or a rate it needs is missing, which the page says above.
    private string? MissingOf(OverviewPool pool) => pool.Own is not null
        ? null
        : pool.Pool.StartsOn > Now ? $"Its plan starts in {pool.Pool.StartsOn.Name}." : "Its sums need the rate that is missing.";

    private async Task SetCurrencyAsync(ChangeEventArgs change)
    {
        if (change.Value?.ToString() is not { } currency || !Currencies.IsKnown(currency)) return;

        await settingsService.SetSummaryCurrencyAsync(currency, DisposalToken);

        _overview = await projectionService.GetOverviewAsync(token: DisposalToken);
        _picks++;
    }

    // A pool, a plot, the plan or a rate changed, in the sidebar or in the dialog: the event comes from that
    // code, so go back through the renderer.
    private void OnChanged(DataChange change)
    {
        _ = InvokeAsync(async () =>
        {
            _overview = await projectionService.GetOverviewAsync(token: DisposalToken);
            StateHasChanged();
        });
    }
}