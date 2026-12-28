using Microsoft.AspNetCore.Components.Authorization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// The signed-in user's menu holds their account, appearance choices and the button to sign out.
/// </summary>
public partial class UserMenu(UserSettingsService settingsService, NavigationManager navigation) : CancellableComponent
{
    private static readonly (Density Density, string Text)[] _densities =
    [
        (Density.Comfortable, "Comfortable"),
        (Density.Cosy, "Cosy"),
        (Density.Compact, "Compact"),
        (Density.Tight, "Tight")
    ];

    private Colour _primaryColour = UserSettings.DefaultPrimaryColour;
    private Density _density;
    private Season _season;
    private bool _reduceMotion;

    [CascadingParameter]
    private Task<AuthenticationState>? AuthenticationState { get; set; }

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    // A visitor who is signed out is shown the layout too, around the line that says so, and nobody's settings can be read then.
    protected override async Task OnInitializedAsync()
    {
        if (AuthenticationState is null || (await AuthenticationState).User.GetUserId() is null) return;

        var settings = await settingsService.GetAsync(DisposalToken);
        _primaryColour = settings.PrimaryColour ?? UserSettings.DefaultPrimaryColour;
        _density = settings.Density;
        _season = settings.Season;
        _reduceMotion = settings.ReduceMotion;
    }

    private async Task SetPrimaryColourAsync(Colour? colour)
    {
        // A change the user made takes no token: it is stored whatever page is shown by then.
        await settingsService.SetPrimaryColourAsync(colour == UserSettings.DefaultPrimaryColour ? null : colour);

        // Nothing was stored for a read-only user, and loading the page again would take the message that
        // says so with it; a shell that is gone by now loads nothing.
        if (IsReadOnly || DisposalToken.IsCancellationRequested) return;

        // The colour's name sits on <html>, which is rendered outside the circuit: load the page again to take it.
        navigation.Refresh(forceReload: true);
    }

    private async Task SetSeasonAsync((Season Season, bool ReduceMotion) choice)
    {
        await settingsService.SetSeasonAsync(choice.Season, choice.ReduceMotion);

        if (IsReadOnly || DisposalToken.IsCancellationRequested) return;

        navigation.Refresh(forceReload: true);
    }

    private async Task SetDensityAsync(Density density)
    {
        await settingsService.SetDensityAsync(density);

        if (IsReadOnly || DisposalToken.IsCancellationRequested) return;

        // The density sits on <html> too.
        navigation.Refresh(forceReload: true);
    }
}