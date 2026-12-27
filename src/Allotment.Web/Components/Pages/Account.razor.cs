using Allotment.Web.Authentication;
using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// The signed-in user's account: who they are signed in as, and the danger zone, where they delete their data
/// or the account with it. Each deletion is asked about first.
/// </summary>
public partial class Account(AccountService accountService, NavigationManager navigation) : CancellableComponent
{
    private const string CannotDelete = "The demo is read only: nothing can be deleted";

    private bool _isAsking;
    private bool _isAskingData;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    // The sidebar hears of it and shows no pools. A change the user made takes no token: it is stored
    // whatever page is shown by then.
    private async Task DeleteDataAsync()
    {
        await accountService.DeleteDataAsync();
        _isAskingData = false;
    }

    private async Task DeleteAccountAsync()
    {
        var isDeleted = await accountService.DeleteAccountAsync();
        _isAsking = false;

        if (!isDeleted || DisposalToken.IsCancellationRequested) return;

        // The page is loaded anew: the request finds no user behind the cookie, signs the browser out
        // and shows the welcome page.
        navigation.NavigateTo(AuthenticationExtensions.WelcomePath, forceLoad: true);
    }
}