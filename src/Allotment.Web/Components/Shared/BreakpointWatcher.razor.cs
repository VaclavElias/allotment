using Microsoft.JSInterop;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Reports the window's breakpoint to its parent: once after the first render, and again whenever the window
/// crosses one. Before the first report the parent does not know the width, and should lay out with CSS alone.
/// </summary>
public partial class BreakpointWatcher(IJSRuntime js) : CancellableComponent, IAsyncDisposable
{
    private DotNetObjectReference<BreakpointWatcher>? _self;
    private IJSObjectReference? _module;
    private IJSObjectReference? _watch;

    /// <summary>
    /// The window's breakpoint is known, or has changed.
    /// </summary>
    [Parameter]
    public EventCallback<ScreenBreakpoint> OnChanged { get; set; }

    /// <summary>
    /// Called by the script with the number of breakpoints the window has reached.
    /// </summary>
    [JSInvokable]
    public Task SetBreakpoint(int reached) =>
        OnChanged.InvokeAsync((ScreenBreakpoint)Math.Clamp(reached, (int)ScreenBreakpoint.Narrow, (int)ScreenBreakpoint.Xxl));

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;

        try
        {
            _self = DotNetObjectReference.Create(this);
            _module = await js.InvokeAsync<IJSObjectReference>("import", DisposalToken, "./Components/Shared/BreakpointWatcher.razor.js");
            _watch = await _module.InvokeAsync<IJSObjectReference>("watch", DisposalToken, _self);
        }
        catch (Exception exception) when (exception is JSDisconnectedException or OperationCanceledException)
        {
            // The browser is gone, or the page was left before the script loaded: there is nobody to tell.
        }
    }

    public async ValueTask DisposeAsync()
    {
        Dispose();

        try
        {
            if (_watch is not null)
            {
                await _watch.InvokeVoidAsync("stop");
                await _watch.DisposeAsync();
            }

            if (_module is not null) await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // The browser is gone, and its listeners with it.
        }

        _self?.Dispose();
    }
}