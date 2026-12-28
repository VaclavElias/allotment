namespace Allotment.Web.Components.Shared;

/// <summary>
/// A component whose loading stops when it is taken off the page: pass <see cref="DisposalToken"/> to every call
/// that loads something, and to none that changes something, since a change the user made is stored whatever page
/// is shown by then (D58). It is for cancellation and for the error of work nobody waits for
/// (<see cref="InvokeFromOutside"/>), and for nothing else; a component that listens to a service overrides
/// <see cref="Dispose(bool)"/> to stop listening and calls the base, and one that is
/// <c>IAsyncDisposable</c> too calls <see cref="Dispose()"/> first in its <c>DisposeAsync</c>: Blazor calls
/// only that one on such a component, and the token would otherwise never be cancelled. The <c>.razor</c>
/// file needs <c>@inherits CancellableComponent</c>, or its two halves disagree about the base class.
/// </summary>
/// <remarks>
/// Blazor ignores a cancelled task, but SQL Server's client can report a query cancelled while it runs as an error
/// of the database, which would end the circuit. Such an error of a component that is gone is dropped here, for what
/// it loads and for what it does on an event. Any other error is not: a change that failed must not pass unnoticed.
/// </remarks>
public abstract class CancellableComponent : ComponentBase, IHandleEvent, IDisposable
{
    private readonly CancellationTokenSource _disposal = new();
    private bool _isDisposed;

    protected CancellableComponent() => DisposalToken = _disposal.Token;

    /// <summary>
    /// Cancelled when the component is disposed. It is read once, so it can still be asked afterwards,
    /// which the source cannot.
    /// </summary>
    protected CancellationToken DisposalToken { get; }

    public override Task SetParametersAsync(ParameterView parameters) => DropErrorOfCancelledQueryAsync(base.SetParametersAsync(parameters));

    /// <summary>
    /// Does on the renderer what an event from outside it asks of the component: a notice of a change, a
    /// navigation, a refusal. Nobody waits for that work, so an error in it is handed to the renderer here,
    /// which shows it as it shows the error of a click. Never start such work as <c>_ = InvokeAsync(...)</c>:
    /// its error would pass unnoticed, and the page would stay as it was with nothing said.
    /// </summary>
    protected void InvokeFromOutside(Func<Task> work) => _ = InvokeAsync(() => ShowErrorOfAsync(work));

    // As ComponentBase handles an event, which cannot be called from here: it draws the component at once,
    // and again when the handler took its time.
    async Task IHandleEvent.HandleEventAsync(EventCallbackWorkItem callback, object? arg)
    {
        var handling = DropErrorOfCancelledQueryAsync(callback.InvokeAsync(arg));
        var isRunning = !handling.IsCompleted;
        StateHasChanged();

        await handling;

        if (isRunning) StateHasChanged();
    }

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

    // What was cancelled is no error, as Blazor has it, and a component that is gone has nowhere to show one.
    private async Task ShowErrorOfAsync(Func<Task> work)
    {
        try
        {
            await DropErrorOfCancelledQueryAsync(work());
        }
        catch (Exception exception) when (exception is not OperationCanceledException && !DisposalToken.IsCancellationRequested)
        {
            await DispatchExceptionAsync(exception);
        }
    }

    private async Task DropErrorOfCancelledQueryAsync(Task work)
    {
        try
        {
            await work;
        }
        catch (Exception exception) when (DisposalToken.IsCancellationRequested && DatabaseErrors.IsCancelledQuery(exception))
        {
            // The component is gone, and nobody waits for what it asked for.
        }
    }
}