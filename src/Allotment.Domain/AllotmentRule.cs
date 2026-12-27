namespace Allotment.Domain;

/// <summary>
/// An allotment: what a pool gives a plot each month, out of its remainder. The plot can be of another pool.
/// The type cannot be called Allotment, which is the root namespace.
/// </summary>
public class AllotmentRule
{
    public int Id { get; set; }

    /// <summary>
    /// The pool the rule takes from.
    /// </summary>
    public int PoolId { get; set; }

    public Pool? Pool { get; set; }

    /// <summary>
    /// The plot the rule gives to.
    /// </summary>
    public int PlotId { get; set; }

    public Plot? Plot { get; set; }

    public AllotmentRuleKind Kind { get; set; }

    /// <summary>
    /// What a fixed rule gives each month, in <see cref="Currency"/>; null for every other kind.
    /// </summary>
    public decimal? Amount { get; set; }

    public string? Currency { get; set; }

    /// <summary>
    /// The part of the pool's income of the month that a percentage rule gives, 10 for a tenth; null for every other kind.
    /// </summary>
    public decimal? Percentage { get; set; }

    /// <summary>
    /// The first month the rule is in force.
    /// </summary>
    public Month FromMonth { get; set; }

    /// <summary>
    /// The last month the rule is in force; null while it has no end.
    /// </summary>
    public Month? UntilMonth { get; set; }

    /// <summary>
    /// The rule's place among the rules: a lower one is worked out first.
    /// </summary>
    public int Position { get; set; }

    /// <summary>
    /// What the database writes with every change of the row, for a save that depends on what it read to
    /// name. None does yet: of two saves the last one wins.
    /// </summary>
    public byte[] Version { get; set; } = [];
}