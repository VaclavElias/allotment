namespace Allotment.Core;

/// <summary>
/// The rules of a pool as its Rules tab shows them, read in one go: the rules by their words, each with how
/// many records it explains, and the ties among them.
/// </summary>
/// <param name="Rules">The rules, by their words.</param>
/// <param name="Ties">The pairs of rules that find one record with nothing to say which takes it.</param>
public sealed record RecordRuleList(IReadOnlyList<RecordRuleSummary> Rules, IReadOnlyList<RuleTie> Ties)
{
    /// <summary>
    /// A pool with no rule, or one the user has no access to.
    /// </summary>
    public static RecordRuleList Empty { get; } = new([], []);
}