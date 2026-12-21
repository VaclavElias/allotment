namespace Allotment.Web.Components.Shared;

/// <summary>
/// How wide the window is, by Bootstrap's breakpoints, narrowest first. The values count the breakpoints
/// the window has reached, which is how <c>BreakpointWatcher.razor.js</c> reports one.
/// </summary>
public enum ScreenBreakpoint
{
    /// <summary>
    /// Below 768px: a phone.
    /// </summary>
    Narrow,

    /// <summary>
    /// From 768px.
    /// </summary>
    Md,

    /// <summary>
    /// From 1024px.
    /// </summary>
    Lg,

    /// <summary>
    /// From 1280px.
    /// </summary>
    Xl,

    /// <summary>
    /// From 1536px, Bootstrap's <c>2xl</c>.
    /// </summary>
    Xxl
}