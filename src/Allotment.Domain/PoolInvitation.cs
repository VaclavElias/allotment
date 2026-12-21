namespace Allotment.Domain;

/// <summary>
/// A link that makes whoever accepts it a member of a pool. It works once and until <see cref="ExpiresAt"/>;
/// one that is accepted or taken back is deleted.
/// </summary>
public class PoolInvitation
{
    public int Id { get; set; }

    public int PoolId { get; set; }

    public Pool? Pool { get; set; }

    /// <summary>
    /// The SHA-256 hash of the link's token. The token itself is shown once, when the invitation is made, and never stored.
    /// </summary>
    public required byte[] TokenHash { get; set; }

    /// <summary>
    /// <see cref="PoolRole.Editor"/> or <see cref="PoolRole.Viewer"/>.
    /// </summary>
    public PoolRole Role { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }
}