namespace Splitwise.Models;

/// <summary>
/// A new group. Splitwise adds you to it automatically.
/// </summary>
public sealed record CreateGroupRequest
{
    /// <summary>The name.</summary>
    public required string Name { get; init; }

    /// <summary>What the group is used for. Not sent if null.</summary>
    public GroupType? GroupType { get; init; }

    /// <summary>Whether to simplify debts by default. Not sent if null.</summary>
    public bool? SimplifyByDefault { get; init; }

    /// <summary>Other users to add to the group.</summary>
    public IReadOnlyList<GroupMemberRequest> Members { get; init; } = [];
}
