using System.Globalization;
using System.Text.RegularExpressions;
using Allotment.Domain.Records;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// The examples of a search of the records, made of the pool's own plots and accounts and of one of its
/// records, so that each finds something when it is tried.
/// </summary>
internal static partial class RecordSearchExamples
{
    /// <summary>
    /// The examples for a pool: the words and the amount are those of the record given, and where there is
    /// none, or no plot or account, made-up ones stand in.
    /// </summary>
    internal static List<SearchExample> For(Pool pool, IReadOnlyList<Account> accounts, Record? sample)
    {
        var words = WordsOf(sample?.Description);
        var size = Math.Abs(sample?.Amount ?? 41.20m);
        var amount = size.ToString(size == decimal.Truncate(size) ? "0" : "0.00", CultureInfo.InvariantCulture);
        var plot = Preferred(pool.Plots.Select(plot => plot.Name)) ?? "Eating out";
        var account = Preferred(accounts.Select(account => account.Name)) ?? "Current";
        var plotTerm = RecordSearch.PlotTerm(plot);
        var accountTerm = RecordSearch.AccountTerm(account);
        var day = sample?.Date ?? DateOnly.FromDateTime(DateTime.Today);
        var yearTerm = RecordSearch.DateTerm(Period.OfYear(day.Year));
        var monthTerm = RecordSearch.DateTerm(Period.Of(Month.Of(day)));

        List<SearchExample> examples = [new(words[0], "This word in a record's description or note, or in the name of its line or its plot, whatever the case and the accents.")];

        if (words.Count > 1)
        {
            examples.Add(new($"{words[0]} {words[1]}", "Every word must be found, in whatever order."));
        }

        examples.AddRange(
        [
            new(amount, "This amount, whether it came in or went out."),
            new("> 500", "More than 500, in or out. With >= 500 it is 500 or more."),
            new("< 20", "Less than 20. With <= 20 it is 20 or less."),
            new(">= 100 <= 200", "From 100 to 200."),
            new(plotTerm, $"What is given to the plot {plot}, or pays a commitment out of it. A dash stands for a space, and a part of the name is enough."),
            new(accountTerm, $"The records of the account {account} alone."),
            new(yearTerm, $"The records of {day.Year} alone. With {monthTerm} it is one month."),
            new($"{accountTerm} > 100", "Several together: what that account has above 100."),
            new($"{plotTerm} {yearTerm}", "A plot and a year: what a year's total of the plot adds up.")
        ]);

        return examples;
    }

    // A name with a space shows the dash, so it comes before one without.
    private static string? Preferred(IEnumerable<string> names)
    {
        var known = names.ToList();

        return known.FirstOrDefault(name => name.Trim().Contains(' ')) ?? known.FirstOrDefault();
    }

    // The first two words of a description that are worth searching for, in small letters.
    private static List<string> WordsOf(string? description)
    {
        var words = LongWord().Matches(description ?? "")
            .Select(word => word.Value.ToLower(CultureInfo.CurrentCulture))
            .Distinct()
            .Take(2)
            .ToList();

        return words.Count > 0 ? words : ["corner", "grocer"];
    }

    [GeneratedRegex(@"\p{L}{4,}")]
    private static partial Regex LongWord();
}