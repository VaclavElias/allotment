using System.Globalization;

namespace Allotment.Domain.Records;

/// <summary>
/// What a search of the records asks for: the words of what was typed, each of which a record must have, the
/// amount a word is where it is a number, and the limits it sets to the amount, as in "> 500".
/// </summary>
public static class RecordSearch
{
    /// <summary>
    /// How many words and limits of a search are looked for: what is typed after them is left out.
    /// </summary>
    public const int MaxWords = 6;

    // The signs a limit starts with, the longer ones first, so ">=" is not read as ">" and a word.
    private static readonly (string Sign, AmountComparison Comparison)[] _signs =
    [
        (">=", AmountComparison.AtLeast),
        ("<=", AmountComparison.AtMost),
        (">", AmountComparison.More),
        ("<", AmountComparison.Less),
        ("=", AmountComparison.Equal)
    ];

    /// <summary>
    /// The words of a search, in the order they were typed, without its limits; none for no text or for
    /// spaces alone.
    /// </summary>
    public static IReadOnlyList<string> Words(string? text) => Terms(text).Words;

    /// <summary>
    /// The limits a search sets to the amount, as in "> 500", ">=500", "&lt; 20", "&lt;= 20" or "= 41.20": the
    /// amount stands against its sign or after a space. A sign with no amount after it is a search half typed
    /// and asks for nothing, and a sign before a word that is no number is part of the word.
    /// </summary>
    public static IReadOnlyList<AmountLimit> Limits(string? text) => Terms(text).Limits;

    /// <summary>
    /// True for a search that asks for something: a word or a limit.
    /// </summary>
    public static bool IsAny(string? text) => Terms(text) is var terms && (terms.Words.Count > 0 || terms.Limits.Count > 0);

    /// <summary>
    /// The amount a word of a search is, without its sign, as in "75.14" or "75,14"; null for a word that is
    /// no number, or is zero. A record's amount is found whichever way its money went.
    /// </summary>
    public static decimal? Amount(string word)
    {
        ArgumentNullException.ThrowIfNull(word);

        return SizeOf(word) is { } size && size != 0 ? size : null;
    }

    private static (List<string> Words, List<AmountLimit> Limits) Terms(string? text)
    {
        var words = new List<string>();
        var limits = new List<AmountLimit>();
        var typed = text?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? [];

        for (var index = 0; index < typed.Length && words.Count + limits.Count < MaxWords; index++)
        {
            var word = typed[index];
            var sign = Array.Find(_signs, known => word.StartsWith(known.Sign, StringComparison.Ordinal));

            if (sign.Sign is null)
            {
                words.Add(word);
            }
            else if (word.Length > sign.Sign.Length)
            {
                if (SizeOf(word[sign.Sign.Length..]) is { } size)
                {
                    limits.Add(new AmountLimit(sign.Comparison, size));
                }
                else
                {
                    words.Add(word);
                }
            }
            else if (index + 1 < typed.Length && SizeOf(typed[index + 1]) is { } next)
            {
                limits.Add(new AmountLimit(sign.Comparison, next));
                index++;
            }
        }

        return (words, limits);
    }

    // The number a word is, without its sign, zero included; null for a word that is no number.
    private static decimal? SizeOf(string word)
    {
        var typed = word.Contains('.') ? word : word.Replace(',', '.');

        return decimal.TryParse(typed, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var amount) ? Math.Abs(amount) : null;
    }
}