using System.Runtime.CompilerServices;

namespace Allotment.Services;

/// <summary>
/// The rule of a name and of a title: trimmed, not empty and no longer than its column.
/// </summary>
internal static class RequiredText
{
    /// <summary>
    /// Returns the text trimmed, or throws when nothing is left of it or it is too long.
    /// <paramref name="what"/> names it in the message, as in "label name".
    /// </summary>
    internal static string Trim(string text, int maxLength, string what, [CallerArgumentExpression(nameof(text))] string? parameterName = null)
    {
        ArgumentNullException.ThrowIfNull(text, parameterName);

        var trimmed = text.Trim();

        if (trimmed.Length == 0 || trimmed.Length > maxLength)
        {
            throw new ArgumentException($"A {what} has between 1 and {maxLength} characters.", parameterName);
        }

        return trimmed;
    }
}