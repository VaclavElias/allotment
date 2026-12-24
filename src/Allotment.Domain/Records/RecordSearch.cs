using System.Globalization;

namespace Allotment.Domain.Records;

/// <summary>
/// What a search of the records asks for: the words of what was typed, each of which a record must have, and
/// the amount a word is where it is a number.
/// </summary>
public static class RecordSearch
{
    /// <summary>
    /// How many words of a search are looked for: what is typed after them is left out.
    /// </summary>
    public const int MaxWords = 6;

    /// <summary>
    /// The words of a search, in the order they were typed; none for no text or for spaces alone.
    /// </summary>
    public static IReadOnlyList<string> Words(string? text) =>
        text is null ? [] : [.. text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Take(MaxWords)];

    /// <summary>
    /// The amount a word of a search is, without its sign, as in "75.14" or "75,14"; null for a word that is
    /// no number, or is zero. A record's amount is found whichever way its money went.
    /// </summary>
    public static decimal? Amount(string word)
    {
        ArgumentNullException.ThrowIfNull(word);

        var typed = word.Contains('.') ? word : word.Replace(',', '.');

        if (!decimal.TryParse(typed, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var amount)) return null;

        return amount == 0 ? null : Math.Abs(amount);
    }
}