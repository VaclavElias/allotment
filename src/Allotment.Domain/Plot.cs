namespace Allotment.Domain;

/// <summary>
/// A purpose inside a pool that money is allotted to and that commitments go out of.
/// </summary>
public class Plot
{
    public const int NameMaxLength = 200;

    public int Id { get; set; }

    public int PoolId { get; set; }

    public Pool? Pool { get; set; }

    public required string Name { get; set; }

    public Colour? Colour { get; set; }

    /// <summary>
    /// The plot's first month.
    /// </summary>
    public Month StartsOn { get; set; }

    /// <summary>
    /// What the plot holds at the start of <see cref="StartsOn"/>, in its pool's currency.
    /// </summary>
    public decimal OpeningBalance { get; set; }

    /// <summary>
    /// What the plot saves towards, with <see cref="TargetMonth"/>; null for a plot that saves towards nothing.
    /// </summary>
    public decimal? Target { get; set; }

    /// <summary>
    /// The month the plot is to hold its <see cref="Target"/> by.
    /// </summary>
    public Month? TargetMonth { get; set; }

    /// <summary>
    /// The plot's place among its pool's plots, lowest first.
    /// </summary>
    public int Position { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// What the database writes with every change of the row, for a save that depends on what it read to
    /// name. None does yet: of two saves the last one wins.
    /// </summary>
    public byte[] Version { get; set; } = [];

    /// <summary>
    /// The shares of commitments that go out of the plot; the line of one can be another pool's.
    /// </summary>
    public List<PlannedLineShare> Shares { get; } = [];

    /// <summary>
    /// The rules that give to the plot; the pool of one can be another.
    /// </summary>
    public List<AllotmentRule> Rules { get; } = [];
}