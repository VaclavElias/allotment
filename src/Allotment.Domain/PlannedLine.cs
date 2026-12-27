namespace Allotment.Domain;

/// <summary>
/// An amount expected on a schedule: an income into its pool, or a commitment out of the plots of its shares.
/// </summary>
public class PlannedLine
{
    public const int NameMaxLength = 200;

    public int Id { get; set; }

    public int PoolId { get; set; }

    public Pool? Pool { get; set; }

    public PlannedLineKind Kind { get; set; }

    public required string Name { get; set; }

    public decimal Amount { get; set; }

    /// <summary>
    /// The ISO 4217 code of the currency the amount is in, which need not be the pool's.
    /// </summary>
    public required string Currency { get; set; }

    /// <summary>
    /// The first date the line falls on.
    /// </summary>
    public DateOnly StartsOn { get; set; }

    /// <summary>
    /// How many months lie between two times the line falls: 0 for once, 1 for every month, 12 for every year.
    /// </summary>
    public int IntervalMonths { get; set; }

    /// <summary>
    /// The last day the line can fall on; null while it has no end.
    /// </summary>
    public DateOnly? EndsOn { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// What the database writes with every change of the line, and of its shares too, since whoever changes
    /// those writes the line's row with them: the version stands for the line with its parts. A save names
    /// the one its dialog was opened with, and stores nothing where the line has moved since.
    /// </summary>
    public byte[] Version { get; set; } = [];

    /// <summary>
    /// A commitment's shares; an income has none.
    /// </summary>
    public List<PlannedLineShare> Shares { get; } = [];
}