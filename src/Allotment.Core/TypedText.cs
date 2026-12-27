namespace Allotment.Core;

/// <summary>
/// The rule of a text a user types that must be there, a name or a description: with the blanks around it
/// taken off it is not empty and no longer than its column.
/// </summary>
public static class TypedText
{
    /// <summary>
    /// The sentence that refuses the text, or null where it holds. <paramref name="what"/> names it in the
    /// sentence, as in "description".
    /// </summary>
    public static string? Refusal(string? text, int maxLength, string what)
    {
        var length = text?.Trim().Length ?? 0;

        return length == 0 || length > maxLength ? $"A {what} has between 1 and {maxLength} characters." : null;
    }
}