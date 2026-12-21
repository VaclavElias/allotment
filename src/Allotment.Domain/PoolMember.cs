namespace Allotment.Domain;

/// <summary>
/// A user a pool is shared with, and as what. The pool's owner has no such row.
/// </summary>
public class PoolMember
{
    public int PoolId { get; set; }

    public Pool? Pool { get; set; }

    public int UserId { get; set; }

    public User? User { get; set; }

    /// <summary>
    /// <see cref="PoolRole.Editor"/> or <see cref="PoolRole.Viewer"/>.
    /// </summary>
    public PoolRole Role { get; set; }

    /// <summary>
    /// The pool's place among this member's pools, as <see cref="Pool.Position"/> is its place among the owner's.
    /// </summary>
    public int Position { get; set; }

    public DateTime AddedAt { get; set; }
}