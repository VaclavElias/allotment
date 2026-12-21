namespace Allotment.Web.Components.Shared;

/// <summary>
/// What a service said when it refused what a user typed, as a dialog shows it.
/// </summary>
internal static class RefusalText
{
    /// <summary>
    /// The exception's message without the name of the parameter, which .NET adds at its end.
    /// </summary>
    internal static string Of(ArgumentException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var suffix = $" (Parameter '{exception.ParamName}')";

        return exception.ParamName is not null && exception.Message.EndsWith(suffix, StringComparison.Ordinal)
            ? exception.Message[..^suffix.Length]
            : exception.Message;
    }
}