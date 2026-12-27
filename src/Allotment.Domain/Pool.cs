namespace Allotment.Domain;

/// <summary>
/// A set of finances kept apart, with its own currency, income, plots and members.
/// </summary>
public class Pool
{
    public const int NameMaxLength = 200;

    public int Id { get; set; }

    public int OwnerId { get; set; }

    public User? Owner { get; set; }

    public required string Name { get; set; }

    /// <summary>
    /// The ISO 4217 code of the currency the pool's remainder and its plots' balances are in.
    /// </summary>
    public required string Currency { get; set; }

    public Colour? Colour { get; set; }

    /// <summary>
    /// The month the pool's plan starts in.
    /// </summary>
    public Month StartsOn { get; set; }

    /// <summary>
    /// What the pool has unallotted at the start of <see cref="StartsOn"/>.
    /// </summary>
    public decimal OpeningRemainder { get; set; }

    /// <summary>
    /// The pool's place among its owner's pools, lowest first.
    /// </summary>
    public int Position { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// What the database writes with every change of the row, for a save that depends on what it read to
    /// name. None does yet: of two saves the last one wins.
    /// </summary>
    public byte[] Version { get; set; } = [];

    /// <summary>
    /// What the signed-in user may do in the pool. It is not stored: the service that loads a pool sets it,
    /// and a pool nobody set it for has the least role.
    /// </summary>
    public PoolRole Role { get; set; }

    /// <summary>
    /// Says whether the signed-in user may add and change the pool's plots, planned lines and rules.
    /// </summary>
    public bool CanEdit => Role >= PoolRole.Editor;

    /// <summary>
    /// The users the pool is shared with. A service loads only the signed-in user's own row.
    /// </summary>
    public List<PoolMember> Members { get; } = [];

    public List<Plot> Plots { get; } = [];

    public List<PlannedLine> Lines { get; } = [];

    /// <summary>
    /// The rules that take from this pool; the plot of one can be another pool's.
    /// </summary>
    public List<AllotmentRule> Rules { get; } = [];

    public List<BankAccount> BankAccounts { get; } = [];

    /// <summary>
    /// The pool's memory of where a description goes.
    /// </summary>
    public List<RecordRule> RecordRules { get; } = [];
}