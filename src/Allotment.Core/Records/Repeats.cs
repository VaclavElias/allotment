using System.Globalization;

namespace Allotment.Core;

/// <summary>
/// Finds what repeats in the records with no planned line (D49): records of one account's currency that go
/// the same way, share their words and come about a month, or a few months, apart. What is found is offered
/// as an income or a commitment and is never made here.
/// </summary>
public static class Repeats
{
    /// <summary>
    /// How many records must be alike before they are said to repeat.
    /// </summary>
    public const int FewestSeen = 3;

    /// <summary>
    /// How many days a record may come before or after the day the interval says: a bank moves a payment
    /// over a weekend, and a month is not always as long.
    /// </summary>
    public const int DaysOff = 8;

    // The fewest letters a description's words must have to say what it is.
    private const int FewestLetters = 3;

    private const decimal DaysInMonth = 30.4375m;

    /// <summary>
    /// Whether a record of this amount that was said to be this can be made a planned line of: money out
    /// that pays no line and is no transfer, or money in that is the pool's income with no line.
    /// </summary>
    public static bool CanBePlanned(decimal amount, RecordExplanation explanation) => amount < 0
        ? explanation is RecordExplanation.None or RecordExplanation.Plots
        : amount > 0 && explanation == RecordExplanation.Income;

    /// <summary>
    /// The words of a description that say what it is, month after month: its longest run of words with no
    /// digit in them, since a bank adds a date or a reference that changes. A rule finds a description by
    /// them, so they stand together in it.
    /// </summary>
    public static string WordsOf(string description)
    {
        var best = "";
        var run = new List<string>();

        foreach (var word in RecordPattern.PhraseOf(description).Split(' ').Append("0"))
        {
            if (!word.Any(char.IsDigit))
            {
                run.Add(word);
                continue;
            }

            var words = string.Join(' ', run);
            run.Clear();

            if (words.Length > best.Length)
            {
                best = words;
            }
        }

        return best;
    }

    /// <summary>
    /// A name for a planned line made of a description's words: words a bank wrote in capitals are written
    /// as a name is.
    /// </summary>
    public static string NameOf(string words)
    {
        ArgumentNullException.ThrowIfNull(words);

        var name = words.Any(char.IsLower) ? words : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(words.ToLowerInvariant());

        return name.Length <= PlannedLine.NameMaxLength ? name : name[..PlannedLine.NameMaxLength].TrimEnd();
    }

    /// <summary>
    /// One record as what a planned line made of it starts with: every month from its day, with its amount,
    /// and out of the plot it was given to, where that is one and the user sees every part of the record.
    /// </summary>
    public static Repeat Of(RecordSummary record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var plotId = record is { HasPartElsewhere: false, Shares.Count: 1 } ? record.Shares[0].PlotId : (int?)null;

        return new Repeat(KindOf(record.Amount), WordsOf(record.Description), Math.Abs(record.Amount), record.Currency, 1, record.Date, [new RepeatedRecord(record.Id, record.Date, record.Amount, record.Explanation)], plotId);
    }

    /// <summary>
    /// What repeats among the records, the largest in a year first. Records that share their words and come
    /// at no regular interval are looked at amount by amount, since one supplier can take two bills. Left
    /// out is what stopped, with no record for two intervals before today, and what a planned line looks
    /// like already.
    /// </summary>
    public static IReadOnlyList<Repeat> Among(IEnumerable<CandidateRecord> records, IEnumerable<CandidateLine> lines, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(lines);

        var known = lines.ToList();
        var repeats = new List<Repeat>();

        // Records are alike that have the same words, the same currency and the same direction. Words with too few letters say nothing.
        var alike = records
            .Where(record => CanBePlanned(record.Amount, record.Explanation))
            .Select(record => (Record: record, Words: WordsOf(record.Description)))
            .Where(found => found.Words.Count(char.IsLetter) >= FewestLetters)
            .GroupBy(found => (found.Record.Currency, IsIn: found.Record.Amount > 0, Key: RecordPattern.KeyOf(found.Words)), found => found.Record);

        foreach (var group in alike)
        {
            var all = InOrder(group);

            // All of them come at one interval: they are one repeat.
            if (IntervalOf(all) is { } interval)
            {
                repeats.Add(Of(all, interval));
                continue;
            }

            // They come at no one interval: one supplier can take two bills, so they are looked at amount by amount.
            foreach (var ofOneAmount in group.GroupBy(record => record.Amount))
            {
                var some = InOrder(ofOneAmount);

                if (IntervalOf(some) is { } intervalOfSome)
                {
                    repeats.Add(Of(some, intervalOfSome));
                }
            }
        }

        // Left out: what stopped, and what a planned line looks like already.
        return [.. repeats
            .Where(repeat => today.DayNumber - repeat.LastDate.DayNumber <= repeat.IntervalMonths * DaysInMonth * 2 + DaysOff)
            .Where(repeat => LineOffers.For(repeat.LastDate, repeat.Records[^1].Amount, repeat.Currency, known) is null)
            .OrderByDescending(repeat => repeat.AYear)
            .ThenBy(repeat => repeat.Words, StringComparer.OrdinalIgnoreCase)];
    }

    private static List<CandidateRecord> InOrder(IEnumerable<CandidateRecord> records) => [.. records.OrderBy(record => record.Date).ThenBy(record => record.Id)];

    private static PlannedLineKind KindOf(decimal amount) => amount > 0 ? PlannedLineKind.Income : PlannedLineKind.Commitment;

    // The plot the records were given to, where every part of theirs is in one and the same. A part the
    // user does not see is in another, so there is none then.
    private static int? PlotOf(IReadOnlyList<CandidateRecord> records)
    {
        if (records.Any(record => record.HasPartElsewhere)) return null;

        var plotIds = records.SelectMany(record => record.PlotIds).Distinct().Take(2).ToList();

        return plotIds.Count == 1 ? plotIds[0] : null;
    }

    private static Repeat Of(IReadOnlyList<CandidateRecord> records, int interval)
    {
        var last = records[^1];
        var day = records.GroupBy(record => record.Date.Day).OrderByDescending(days => days.Count()).ThenBy(days => days.Key).First().Key;

        return new Repeat(KindOf(last.Amount), WordsOf(last.Description), Math.Abs(last.Amount), last.Currency, interval, Month.Of(records[0].Date).Day(day), [.. records.Select(record => new RepeatedRecord(record.Id, record.Date, record.Amount, record.Explanation))], PlotOf(records));
    }

    // How many months lie between two of the records, the oldest first, where they come at a regular
    // interval; null where there are too few or they do not. The interval is that of the middle gap, every
    // gap is one interval or several, where a payment was missed, and at least two are one.
    private static int? IntervalOf(IReadOnlyList<CandidateRecord> records)
    {
        if (records.Count < FewestSeen) return null;

        var gaps = records.Zip(records.Skip(1), (earlier, later) => later.Date.DayNumber - earlier.Date.DayNumber).ToList();
        var interval = (int)Math.Round(gaps.Order().ElementAt(gaps.Count / 2) / DaysInMonth);

        if (interval is < 1 or > 12) return null;

        var days = interval * DaysInMonth;
        var single = 0;

        foreach (var gap in gaps)
        {
            var steps = (int)Math.Round(gap / days);

            if (steps < 1 || Math.Abs(gap - steps * days) > DaysOff) return null;

            if (steps == 1)
            {
                single++;
            }
        }

        return single >= 2 ? interval : null;
    }
}