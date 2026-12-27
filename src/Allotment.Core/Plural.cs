namespace Allotment.Core;

/// <summary>
/// Says a count in words, as in "no plots", "one plot" and "3 plots".
/// </summary>
public static class Plural
{
    public static string Of(int count, string one, string many) => count switch
    {
        0 => $"no {many}",
        1 => $"one {one}",
        _ => $"{count} {many}"
    };

    /// <summary>
    /// A count in words where it starts a sentence: "One record", not "one record".
    /// </summary>
    public static string Sentence(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }
}