using System.Globalization;

namespace Allotment.Domain.Records;

/// <summary>
/// What a search of the records asks for: the words of what was typed, each of which a record must have, the
/// amount a word is where it is a number, the limits it sets to the amount, as in "> 500", and the plots it
/// names, as in "plot:food".
/// </summary>
public static class RecordSearch
{
    /// <summary>
    /// How many words, limits and plots of a search are looked for: what is typed after them is left out.
    /// </summary>
    public const int MaxWords = 6;

    // What a word that names a plot starts with, in whatever case.
    private const string PlotPrefix = "plot:";

    // A plot is found by its name whatever the case and the accents, as a word is.
    private const CompareOptions NameOptions = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    private static readonly CompareInfo _names = CultureInfo.InvariantCulture.CompareInfo;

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
    /// The words of a search, in the order they were typed, without its limits and the plots it names; none
    /// for no text or for spaces alone.
    /// </summary>
    public static IReadOnlyList<string> Words(string? text) => Terms(text).Words;

    /// <summary>
    /// The limits a search sets to the amount, as in "> 500", ">=500", "&lt; 20", "&lt;= 20" or "= 41.20": the
    /// amount stands against its sign or after a space. A sign with no amount after it is a search half typed
    /// and asks for nothing, and a sign before a word that is no number is part of the word.
    /// </summary>
    public static IReadOnlyList<AmountLimit> Limits(string? text) => Terms(text).Limits;

    /// <summary>
    /// The plots a search names, as in "plot:food" or "plot:eating-out": a dash stands for a space, since a
    /// space ends a word of a search. A record must be given to each. "plot:" with no name after it is a
    /// search half typed and asks for nothing.
    /// </summary>
    public static IReadOnlyList<string> Plots(string? text) => Terms(text).Plots;

    /// <summary>
    /// The ids of the plots a name of a search means: those called so, whatever the case and the accents and
    /// with a dash taken as a space, and where none is called so, those with it in their name. So "tax" is
    /// the plot Tax alone where there is one, and "eat" finds Eating out.
    /// </summary>
    public static IReadOnlyList<int> PlotsNamed(string name, IEnumerable<Plot> plots)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(plots);

        var asked = Spaced(name);

        if (asked.Length == 0) return [];

        var named = plots.Select(plot => (plot.Id, Name: Spaced(plot.Name))).ToList();
        var called = named.Where(plot => _names.Compare(plot.Name, asked, NameOptions) == 0).ToList();

        if (called.Count == 0)
        {
            called = [.. named.Where(plot => _names.IndexOf(plot.Name, asked, NameOptions) >= 0)];
        }

        return [.. called.Select(plot => plot.Id)];
    }

    /// <summary>
    /// True for a search that asks for something: a word, a limit or a plot.
    /// </summary>
    public static bool IsAny(string? text) => Terms(text) is var terms && (terms.Words.Count > 0 || terms.Limits.Count > 0 || terms.Plots.Count > 0);

    /// <summary>
    /// The amount a word of a search is, without its sign, as in "75.14" or "75,14"; null for a word that is
    /// no number, or is zero. A record's amount is found whichever way its money went.
    /// </summary>
    public static decimal? Amount(string word)
    {
        ArgumentNullException.ThrowIfNull(word);

        return SizeOf(word) is { } size && size != 0 ? size : null;
    }

    private static (List<string> Words, List<AmountLimit> Limits, List<string> Plots) Terms(string? text)
    {
        var words = new List<string>();
        var limits = new List<AmountLimit>();
        var plots = new List<string>();
        var typed = text?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? [];

        for (var index = 0; index < typed.Length && words.Count + limits.Count + plots.Count < MaxWords; index++)
        {
            var word = typed[index];

            if (word.StartsWith(PlotPrefix, StringComparison.OrdinalIgnoreCase))
            {
                if (Spaced(word[PlotPrefix.Length..]) is { Length: > 0 } plot)
                {
                    plots.Add(plot);
                }

                continue;
            }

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

        return (words, limits, plots);
    }

    // A name with a space for each dash, as it is compared: a search has no other way to type a space.
    private static string Spaced(string name) => name.Replace('-', ' ').Trim();

    // The number a word is, without its sign, zero included; null for a word that is no number.
    private static decimal? SizeOf(string word)
    {
        var typed = word.Contains('.') ? word : word.Replace(',', '.');

        return decimal.TryParse(typed, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var amount) ? Math.Abs(amount) : null;
    }
}