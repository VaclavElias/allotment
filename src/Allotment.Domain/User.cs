namespace Allotment.Domain;

/// <summary>
/// A person who signs in to Allotment. Identified by Allotment's own id; external sign-ins are <see cref="UserLogin"/> rows.
/// </summary>
public class User
{
    public int Id { get; set; }

    public required string DisplayName { get; set; }

    public required string Email { get; set; }

    public string? AvatarUrl { get; set; }

    public DateTime CreatedAt { get; set; }

    public UserSettings Settings { get; set; } = new();

    public List<UserLogin> Logins { get; } = [];

    /// <summary>
    /// The pools the user owns; those shared with the user are not among them.
    /// </summary>
    public List<Pool> Pools { get; } = [];
}