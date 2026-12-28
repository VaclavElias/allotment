using System.Globalization;

namespace Allotment.Core;

/// <summary>
/// What a search of the records asks for: the words of what was typed, each of which a record must have, the
/// amount a word is where it is a number, the limits it sets to the amount, as in "> 500", the plots it
/// names, as in "plot:food", the accounts, as in "account:credit-card", and the months or years, as in
/// "date:2026-11" and "date:2026".
/// </summary>
public static class RecordSearch
{
    /// <summary>
    /// How many words, limits, plots and accounts of a search are looked for: what is typed after them is left out.
    /// </summary>
    public const int MaxWords = 6;

    // What a word that names a plot or an account starts with, in whatever case.
    private const string PlotPrefix = "plot:";
    private const string AccountPrefix = "account:";
    private const string DatePrefix = "date:";

    // A plot or an account is found by its name whatever the case and the accents, as a word is.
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
    /// The words of a search, in the order they were typed, without its limits and the plots, the accounts and
    /// the months or years it names; none for no text or for spaces alone.
    /// </summary>
    public static IReadOnlyList<string> Words(string? text) => Terms.Of(text).Words;

    /// <summary>
    /// The limits a search sets to the amount, as in "> 500", ">=500", "&lt; 20", "&lt;= 20" or "= 41.20": the
    /// amount stands against its sign or after a space. A sign with no amount after it is a search half typed
    /// and asks for nothing, and a sign before a word that is no number is part of the word.
    /// </summary>
    public static IReadOnlyList<AmountLimit> Limits(string? text) => Terms.Of(text).Limits;

    /// <summary>
    /// The plots a search names, as in "plot:food" or "plot:eating-out": a dash stands for a space, since a
    /// space ends a word of a search. A record must be given to each. "plot:" with no name after it is a
    /// search half typed and asks for nothing.
    /// </summary>
    public static IReadOnlyList<string> Plots(string? text) => Terms.Of(text).Plots;

    /// <summary>
    /// The ids of the plots a name of a search means: those called so, whatever the case and the accents and
    /// with a dash taken as a space, and where none is called so, those with it in their name. So "tax" is
    /// the plot Tax alone where there is one, and "eat" finds Eating out. The plots come by id and name.
    /// </summary>
    public static IReadOnlyList<int> PlotsNamed(string name, IEnumerable<(int Id, string Name)> plots)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(plots);

        return Named(name, plots);
    }

    /// <summary>
    /// What is typed to find the records of the plot with this name: "plot:eating-out" for "Eating out".
    /// </summary>
    public static string PlotTerm(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return PlotPrefix + Dashed(name);
    }

    /// <summary>
    /// The accounts a search names, as in "account:current" or "account:credit-card", with a dash for a space
    /// as a plot has it. A record is of each, so two accounts named find nothing. "account:" with no name
    /// after it asks for nothing.
    /// </summary>
    public static IReadOnlyList<string> BankAccounts(string? text) => Terms.Of(text).BankAccounts;

    /// <summary>
    /// The ids of the accounts a name of a search means, found as plots are: those called so, and where none
    /// is called so, those with it in their name.
    /// </summary>
    public static IReadOnlyList<int> BankAccountsNamed(string name, IEnumerable<(int Id, string Name)> accounts)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(accounts);

        return Named(name, accounts);
    }

    /// <summary>
    /// What is typed to list the records of the account with this name: "account:credit-card" for "Credit Card".
    /// </summary>
    public static string AccountTerm(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return AccountPrefix + Dashed(name);
    }

    /// <summary>
    /// The months and the years a search names, as in "date:2026-11" or "date:2026": a record is of a day in
    /// each, so a year and one of its months find that month, and two months find nothing. "date:" with
    /// anything else after it is a search half typed and asks for nothing.
    /// </summary>
    public static IReadOnlyList<Period> Periods(string? text) => Terms.Of(text).Periods;

    /// <summary>
    /// What is typed to find the records of a month or of a year: "date:2026-11", "date:2026".
    /// </summary>
    public static string DateTerm(Period period) => DatePrefix + period;

    /// <summary>
    /// True for a search that asks for something: a word, a limit, a plot, an account, or a month or a year.
    /// </summary>
    public static bool IsAny(string? text) => Terms.Of(text).Count > 0;

    /// <summary>
    /// The amount a word of a search is, without its sign, as in "75.14" or "75,14"; null for a word that is
    /// no number, or is zero. A record's amount is found whichever way its money went.
    /// </summary>
    public static decimal? Amount(string word)
    {
        ArgumentNullException.ThrowIfNull(word);

        return SizeOf(word) is { } size && size != 0 ? size : null;
    }

    // The ids of the things a name means: those called so, and where none is, those with it in their name.
    private static IReadOnlyList<int> Named(string name, IEnumerable<(int Id, string Name)> things)
    {
        var asked = Spaced(name);

        if (asked.Length == 0) return [];

        var named = things.Select(thing => (thing.Id, Name: Spaced(thing.Name))).ToList();
        var called = named.Where(thing => _names.Compare(thing.Name, asked, NameOptions) == 0).ToList();

        if (called.Count == 0)
        {
            called = [.. named.Where(thing => _names.IndexOf(thing.Name, asked, NameOptions) >= 0)];
        }

        return [.. called.Select(thing => thing.Id)];
    }

    // A name as it is compared, with one space for its dashes and its spaces: a search has no other way to
    // type a space, so "Savings - Holiday" is "savings-holiday" there.
    private static string Spaced(string name) => string.Join(' ', name.Replace('-', ' ').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // A name as it is typed in a search: in small letters, with a dash for its spaces.
    private static string Dashed(string name) => Spaced(name).Replace(' ', '-').ToLowerInvariant();

    // The number a word is, without its sign, zero included; null for a word that is no number.
    private static decimal? SizeOf(string word)
    {
        var typed = word.Contains('.') ? word : word.Replace(',', '.');

        return decimal.TryParse(typed, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var amount) ? Math.Abs(amount) : null;
    }

    // What the text of a search holds, read word by word: MaxWords of them at most, and what is typed after
    // them is left out.
    private sealed class Terms
    {
        private Terms()
        {
        }

        internal List<string> Words { get; } = [];

        internal List<AmountLimit> Limits { get; } = [];

        internal List<string> Plots { get; } = [];

        internal List<string> BankAccounts { get; } = [];

        internal List<Period> Periods { get; } = [];

        internal int Count => Words.Count + Limits.Count + Plots.Count + BankAccounts.Count + Periods.Count;

        internal static Terms Of(string? text)
        {
            var terms = new Terms();
            var typed = text?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? [];

            for (var index = 0; index < typed.Length && terms.Count < MaxWords; index++)
            {
                var word = typed[index];

                if (TakesName(word, PlotPrefix, terms.Plots) || TakesName(word, AccountPrefix, terms.BankAccounts) || terms.TakesPeriod(word)) continue;

                // A sign that stands alone has its amount in the word after it, which is read with it.
                if (terms.TakesTheNextWord(word, index + 1 < typed.Length ? typed[index + 1] : null))
                {
                    index++;
                }
            }

            return terms;
        }

        // True for a word that names a plot or an account, as in "plot:eating-out". Its name is added,
        // unless nothing follows the prefix.
        private static bool TakesName(string word, string prefix, List<string> names)
        {
            if (!word.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;

            if (Spaced(word[prefix.Length..]) is { Length: > 0 } name)
            {
                names.Add(name);
            }

            return true;
        }

        // True for a word that names a month or a year, as in "date:2026-11". One that cannot be read is
        // dropped.
        private bool TakesPeriod(string word)
        {
            if (!word.StartsWith(DatePrefix, StringComparison.OrdinalIgnoreCase)) return false;

            if (Period.Parse(word[DatePrefix.Length..]) is { } period)
            {
                Periods.Add(period);
            }

            return true;
        }

        // A limit to the amount, as in ">500" and "> 500", or else a plain word. True where the sign stood
        // alone and the word after it was its amount. A sign before what is no number is a word, and a sign
        // with no amount after it is dropped.
        private bool TakesTheNextWord(string word, string? next)
        {
            var sign = Array.Find(_signs, known => word.StartsWith(known.Sign, StringComparison.Ordinal));

            if (sign.Sign is null)
            {
                Words.Add(word);
            }
            else if (word.Length > sign.Sign.Length)
            {
                if (SizeOf(word[sign.Sign.Length..]) is { } size)
                {
                    Limits.Add(new AmountLimit(sign.Comparison, size));
                }
                else
                {
                    Words.Add(word);
                }
            }
            else if (next is not null && SizeOf(next) is { } nextSize)
            {
                Limits.Add(new AmountLimit(sign.Comparison, nextSize));

                return true;
            }

            return false;
        }
    }
}