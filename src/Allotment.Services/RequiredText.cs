using System.Runtime.CompilerServices;

namespace Allotment.Services;

/// <summary>
/// The rule of a name and of a title, for the services whose changes do not say how they ended yet: trimmed,
/// not empty and no longer than its column, as <see cref="TypedText"/> says it.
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

        if (TypedText.Refusal(text, maxLength, what) is { } refusal)
        {
            throw new ArgumentException(refusal, parameterName);
        }

        return text.Trim();
    }
}