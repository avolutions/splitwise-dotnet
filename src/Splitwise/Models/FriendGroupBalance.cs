namespace Splitwise.Models;

/// <summary>
/// The balance with a friend in one group.
/// </summary>
public sealed record FriendGroupBalance
{
    /// <summary>The group's ID. 0 for expenses outside any group.</summary>
    public required long GroupId { get; init; }

    /// <summary>The balance in this group, one entry per currency.</summary>
    public IReadOnlyList<Balance> Balance { get; init; } = [];
}
