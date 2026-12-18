namespace Allotment.Domain;

/// <summary>
/// One external sign-in of a user: the provider and the subject the provider gives the user.
/// </summary>
public class UserLogin
{
    public required string Provider { get; set; }

    public required string ProviderKey { get; set; }

    public int UserId { get; set; }

    public User? User { get; set; }
}