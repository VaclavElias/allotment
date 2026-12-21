namespace Allotment.Domain;

/// <summary>
/// What a user may do in a pool, from least to most. A member is an editor or a viewer; the owner is
/// <see cref="Pool.OwnerId"/> and is never stored as a member.
/// </summary>
public enum PoolRole
{
    /// <summary>
    /// Reads the pool: its plots, its planned lines, its rules and its months.
    /// </summary>
    Viewer,

    /// <summary>
    /// Adds and changes the pool's plots, planned lines and rules.
    /// </summary>
    Editor,

    /// <summary>
    /// An editor who also renames, shares and deletes the pool.
    /// </summary>
    Owner
}