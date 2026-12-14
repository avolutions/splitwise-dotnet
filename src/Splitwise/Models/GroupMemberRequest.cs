namespace Splitwise.Models;

/// <summary>
/// A user to add to a group: either an existing Splitwise user by ID, or anyone by email address.
/// </summary>
/// <remarks>
/// Create one with <see cref="ById"/> or <see cref="ByEmail"/>.
/// </remarks>
public sealed record GroupMemberRequest
{
    private GroupMemberRequest()
    {
    }

    /// <summary>The ID of an existing user, if added by ID.</summary>
    public long? UserId { get; private init; }

    /// <summary>The email address, if added by email.</summary>
    public string? Email { get; private init; }

    /// <summary>The first name, if added by email.</summary>
    public string? FirstName { get; private init; }

    /// <summary>The last name, if added by email.</summary>
    public string? LastName { get; private init; }

    /// <summary>
    /// An existing Splitwise user, for example a friend.
    /// </summary>
    /// <param name="userId">The user's ID.</param>
    public static GroupMemberRequest ById(long userId) => new() { UserId = userId };

    /// <summary>
    /// A user by email address. Splitwise invites them if they have no account yet.
    /// </summary>
    /// <param name="email">The email address.</param>
    /// <param name="firstName">The first name.</param>
    /// <param name="lastName">The last name. Splitwise requires it when adding to an existing group.</param>
    /// <exception cref="ArgumentException"><paramref name="email"/> or <paramref name="firstName"/> is empty.</exception>
    public static GroupMemberRequest ByEmail(string email, string firstName, string? lastName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        return new() { Email = email, FirstName = firstName, LastName = lastName };
    }
}
