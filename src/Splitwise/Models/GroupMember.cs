namespace Splitwise.Models;

/// <summary>
/// A member of a group, with their balance in that group.
/// </summary>
public sealed record GroupMember : User
{
    /// <summary>The member's balance in the group, one entry per currency.</summary>
    public IReadOnlyList<Balance> Balance { get; init; } = [];
}
