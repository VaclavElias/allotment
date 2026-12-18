namespace Allotment.Web.Components.Shared;

/// <summary>
/// What the components share about a user who may only look, as the demo's user. The shell cascades whether
/// the signed-in user is one, and a component takes it with
/// <c>[CascadingParameter(Name = ReadOnlyUser.CascadeName)] private bool IsReadOnly { get; set; }</c>.
/// A control that creates something is disabled for such a user; one that changes something stays, and the
/// services refuse the change.
/// </summary>
internal static class ReadOnlyUser
{
    internal const string CascadeName = "IsReadOnly";

    /// <summary>
    /// The title of a control that is disabled because it would create something.
    /// </summary>
    internal const string CannotAdd = "The demo is read only: nothing can be added";
}