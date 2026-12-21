using Microsoft.JSInterop;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// A modal dialog that is open for as long as it is rendered. Whoever shows it takes it away when
/// <see cref="OnClosed"/> is raised, which happens however it was closed: by <see cref="CloseAsync"/>,
/// by Escape or by a click beside it.
/// </summary>
public partial class ModalDialog(IJSRuntime js) : CancellableComponent, IAsyncDisposable
{
    private ElementReference _dialog;
    private IJSObjectReference? _module;

    [Parameter, EditorRequired]
    public string Label { get; set; } = "";

    [Parameter]
    public string? Class { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;

        try
        {
            _module = await js.InvokeAsync<IJSObjectReference>("import", DisposalToken, "./Components/Shared/ModalDialog.razor.js");
            await _module.InvokeVoidAsync("show", DisposalToken, _dialog);
        }
        catch (Exception exception) when (exception is JSDisconnectedException or OperationCanceledException)
        {
            // The browser is gone, or the dialog was taken away before it opened: there is nothing to open.
        }
    }

    public async ValueTask DisposeAsync()
    {
        Dispose();

        if (_module is null) return;

        try
        {
            await _module.InvokeVoidAsync("release");
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // The browser is gone, and the page's state with it.
        }
    }

    /// <summary>
    /// Asks the browser to close the dialog; its close event then raises <see cref="OnClosed"/>, as it does after Escape.
    /// </summary>
    public async Task CloseAsync()
    {
        if (_module is null) return;

        try
        {
            await _module.InvokeVoidAsync("close", DisposalToken, _dialog);
        }
        catch (Exception exception) when (exception is JSDisconnectedException or OperationCanceledException)
        {
            // The browser is gone, and the dialog with it.
        }
    }
}