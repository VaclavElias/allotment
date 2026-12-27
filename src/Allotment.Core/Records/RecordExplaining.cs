namespace Allotment.Core;

/// <summary>
/// What can be said of a record, and what is said of one when nobody says anything (D44, D45): the sums of
/// explaining that need no database.
/// </summary>
public static class RecordExplaining
{
    /// <summary>
    /// What a record of this amount is until something is said of it (Q21): money in is the pool's income,
    /// and money out is not explained.
    /// </summary>
    public static RecordExplanation StartsAs(decimal amount) => amount > 0 ? RecordExplanation.Income : RecordExplanation.None;

    /// <summary>
    /// Whether a record that was said to be this, of this amount, is still as it started: money out that is
    /// not explained, or money in that is the income it began as. Only such a record is taken by a rule or
    /// offered a planned line.
    /// </summary>
    public static bool IsOpen(RecordExplanation explanation, decimal amount) => explanation == StartsAs(amount);

    /// <summary>
    /// Whether a record of this amount can be explained in this way: only money in is income, an income is
    /// the line of money in and a commitment the line of money out. A transfer and plots take both, since a
    /// refund is money in that goes back to its plot.
    /// </summary>
    public static bool Fits(RecordExplanation explanation, decimal amount, PlannedLineKind? lineKind = null) => explanation switch
    {
        RecordExplanation.Income => amount > 0,
        RecordExplanation.Line => lineKind == (amount > 0 ? PlannedLineKind.Income : PlannedLineKind.Commitment),
        _ => true
    };

    /// <summary>
    /// The rule that explains a record with this description and this amount, or null when none does. Of the
    /// rules that find it and fit it, the one that found it by the longest phrase is the most particular and
    /// wins, of two as long the one that is about money in or money out alone, and then the one that comes
    /// first in the pool. A rule that leads to a line is loaded with it.
    /// </summary>
    public static RecordRule? RuleFor(string description, decimal amount, IEnumerable<RecordRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        return Finding(description, amount, rules).Select(found => found.Rule).FirstOrDefault();
    }

    /// <summary>
    /// Whether a record that is explained in this way, pays this line and is given to these plots is
    /// explained as the rule says: it pays the rule's line, is given whole to the rule's plot, or is the
    /// income or the transfer the rule makes of a record.
    /// </summary>
    public static bool IsAs(RecordRule rule, RecordExplanation explanation, int? plannedLineId, IReadOnlyCollection<int> plotIds)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(plotIds);

        if (explanation != rule.Explanation) return false;

        return explanation switch
        {
            RecordExplanation.Line => plannedLineId == rule.PlannedLineId,
            RecordExplanation.Plots => rule.PlotId is { } plotId && plotIds.Count == 1 && plotIds.Contains(plotId),
            _ => true
        };
    }

    /// <summary>
    /// The ties among a pool's rules, over the records given by their descriptions and amounts: two rules
    /// that find one record by phrases as long, are as particular about its direction and lead to different
    /// places, so that only their order in the pool says which takes it. Each pair of rules is there once,
    /// by the rules' ids, with the first description it was seen on and how many records it is about, in the
    /// order of the rules in the pool.
    /// </summary>
    public static IReadOnlyList<RuleTie> Ties(IEnumerable<RecordRule> rules, IEnumerable<(string Description, decimal Amount)> records)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(records);

        var pool = rules.ToList();

        if (pool.Count < 2) return [];

        Dictionary<(int Taking, int Other), (RuleTie Tie, RecordRule Taking, RecordRule Other)> ties = [];

        foreach (var same in records.GroupBy(record => (record.Description, IsIn: record.Amount > 0)))
        {
            var found = Finding(same.Key.Description, same.First().Amount, pool);

            foreach (var other in found.Skip(1).TakeWhile(other => Rank(other) == Rank(found[0])))
            {
                var (taking, takingPhrase) = found[0];

                if (LeadsWhere(other.Rule) == LeadsWhere(taking)) continue;

                var key = (taking.Id, other.Rule.Id);

                ties[key] = ties.TryGetValue(key, out var seen)
                    ? seen with { Tie = seen.Tie with { Records = seen.Tie.Records + same.Count() } }
                    : (new RuleTie(taking.Id, takingPhrase, other.Rule.Id, other.Phrase, same.Key.Description, same.Count()), taking, other.Rule);
            }
        }

        return [.. ties.Values
            .OrderBy(seen => seen.Taking.Position)
            .ThenBy(seen => seen.Taking.Id)
            .ThenBy(seen => seen.Other.Position)
            .ThenBy(seen => seen.Other.Id)
            .Select(seen => seen.Tie)];
    }

    // The rules that find a record and fit it, each with the phrase it found it by, the one that takes it
    // first.
    private static List<(RecordRule Rule, string Phrase)> Finding(string description, decimal amount, IEnumerable<RecordRule> rules) =>
    [
        .. rules
            .Where(rule => Fits(rule.Explanation, amount, rule.Line?.Kind))
            .Select(rule => (Rule: rule, Phrase: RecordPattern.Of(rule).Found(description, amount)))
            .Where(found => found.Phrase is not null)
            .Select(found => (found.Rule, Phrase: found.Phrase!))
            .OrderByDescending(Rank)
            .ThenBy(found => found.Rule.Position)
            .ThenBy(found => found.Rule.Id)
    ];

    // How particular a rule was about a record: the length of the phrase it found, and then whether it is
    // about one direction alone.
    private static (int Length, bool IsOneWay) Rank((RecordRule Rule, string Phrase) found) => (RecordPattern.LengthOf(found.Phrase), found.Rule.Direction != RecordDirection.Any);

    private static (RecordExplanation Explanation, int? PlannedLineId, int? PlotId) LeadsWhere(RecordRule rule) => (rule.Explanation, rule.PlannedLineId, rule.PlotId);
}