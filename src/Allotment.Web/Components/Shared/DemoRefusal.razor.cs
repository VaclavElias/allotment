namespace Allotment.Web.Components.Shared;

/// <summary>
/// Tells a read-only user that nothing is saved, whenever <see cref="CurrentUser"/> refused a change.
/// </summary>
public partial class DemoRefusal(CurrentUser currentUser) : CancellableComponent
{
    private static readonly TimeSpan _refusalShownFor = TimeSpan.FromSeconds(4);

    private bool _isRefusalShown;
    private int _refusalCount;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    protected override void OnInitialized() => currentUser.ChangeRefused += OnChangeRefused;

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            currentUser.ChangeRefused -= OnChangeRefused;
        }

        base.Dispose(isDisposing);
    }

    private void OnChangeRefused() => InvokeFromOutside(ShowRefusalAsync);

    // A second refusal while the message shows keeps it for its own few seconds: only the latest one takes it away.
    private async Task ShowRefusalAsync()
    {
        var refusal = ++_refusalCount;

        _isRefusalShown = true;
        StateHasChanged();

        try
        {
            await Task.Delay(_refusalShownFor, DisposalToken);
        }
        catch (OperationCanceledException)
        {
            // The page is gone, and the message with it.
            return;
        }

        if (refusal != _refusalCount) return;

        _isRefusalShown = false;
        StateHasChanged();
    }
}