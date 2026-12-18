namespace Allotment.Web.Components.Shared;

/// <summary>
/// A component whose work stops when it is taken off the page: pass <see cref="DisposalToken"/> to every call
/// of a service. It is for cancellation only; a component that listens to a service overrides
/// <see cref="Dispose(bool)"/> to stop listening and calls the base. The <c>.razor</c> file needs
/// <c>@inherits CancellableComponent</c>, or its two halves disagree about the base class.
/// </summary>
public abstract class CancellableComponent : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource _disposal = new();
    private bool _isDisposed;

    protected CancellableComponent() => DisposalToken = _disposal.Token;

    /// <summary>
    /// Cancelled when the component is disposed. It is read once, so it can still be asked afterwards,
    /// which the source cannot.
    /// </summary>
    protected CancellationToken DisposalToken { get; }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool isDisposing)
    {
        if (_isDisposed || !isDisposing) return;

        _disposal.Cancel();
        _disposal.Dispose();
        _isDisposed = true;
    }
}