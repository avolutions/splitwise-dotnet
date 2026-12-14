namespace Splitwise.Models;

/// <summary>
/// A user to add as a friend, by email address.
/// </summary>
public sealed record CreateFriendRequest
{
    /// <summary>The email address.</summary>
    public required string Email { get; init; }

    /// <summary>The first name. Required by Splitwise if the user has no account yet; ignored otherwise.</summary>
    public string? FirstName { get; init; }

    /// <summary>The last name. Ignored if the user already has an account.</summary>
    public string? LastName { get; init; }
}
