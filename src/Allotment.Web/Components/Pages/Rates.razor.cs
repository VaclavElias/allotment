using System.Globalization;
using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// The rates of the currencies the signed-in user's plan uses: the latest reference rate of each, and the
/// user's own planning rate beside it, to set or clear. The page hears of a change, here or in another
/// window, and reads the rates again.
/// </summary>
public partial class Rates(RateService rateService, ChangeNotifier changes) : CancellableComponent
{
    private readonly LatestRequest _loads = new();
    private List<CurrencyRate>? _rates;
    private string? _editing;
    private decimal? _typed;

    protected override async Task OnInitializedAsync()
    {
        changes.Changed += OnChanged;

        await LoadAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    private static string Number(decimal rate) => rate.ToString("0.######", CultureInfo.InvariantCulture);

    private static string ReferenceText(CurrencyRate rate) => rate is { Rate: { } reference, Date: { } date }
        ? $"1 EUR = {Number(reference)} {rate.Currency}, the reference rate of {ScheduleText.Date(date)}"
        : "No reference rate has been fetched yet, so a total needs a planning rate.";

    // The box starts with the rate in use, which is what most changes start from, as it would be typed.
    private void Edit(CurrencyRate rate)
    {
        _editing = rate.Currency;
        _typed = rate.InUseTrimmed;
    }

    private async Task SaveAsync(CurrencyRate rate)
    {
        if (_typed is not > 0) return;

        // A change the user made takes no token: it is stored whatever page is shown by then.
        await rateService.SetPlanningRateAsync(rate.Currency, _typed.Value);
        _editing = null;
    }

    private Task ClearAsync(CurrencyRate rate) => rateService.ClearPlanningRateAsync(rate.Currency);

    // A rate changed, or what uses a currency did: the event comes from that code, so go back through the renderer.
    private void OnChanged(ChangeNotice notice)
    {
        if (!notice.IsAny(DataChange.Rates, DataChange.Plan, DataChange.Pools)) return;

        InvokeFromOutside(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }

    // Two notices of one change ask once, and an answer that another load overtook is dropped (D58).
    private async Task LoadAsync()
    {
        if (await _loads.BeginAsync() is not { } request) return;

        var rates = await rateService.GetRatesAsync(DisposalToken);

        if (_loads.IsLatest(request)) _rates = rates;
    }
}