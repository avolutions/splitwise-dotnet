namespace Splitwise.Models;

/// <summary>
/// A Splitwise group.
/// </summary>
/// <remarks>
/// When listing groups, Splitwise includes a group with ID 0 that holds the expenses outside any group.
/// </remarks>
public sealed record Group
{
    /// <summary>The group's ID. 0 for the expenses outside any group.</summary>
    public required long Id { get; init; }

    /// <summary>The name.</summary>
    public required string Name { get; init; }

    /// <summary>What the group is used for.</summary>
    public GroupType GroupType { get; init; }

    /// <summary>When the group last changed.</summary>
    public DateTimeOffset? UpdatedAt { get; init; }

    /// <summary>True if debts in the group are simplified by default.</summary>
    public bool SimplifyByDefault { get; init; }

    /// <summary>The members, with their balances in the group.</summary>
    public IReadOnlyList<GroupMember> Members { get; init; } = [];

    /// <summary>The debts between members as recorded.</summary>
    public IReadOnlyList<Debt> OriginalDebts { get; init; } = [];

    /// <summary>The debts after simplification: fewer payments that settle the same balances.</summary>
    public IReadOnlyList<Debt> SimplifiedDebts { get; init; } = [];

    /// <summary>The avatar, if Splitwise returned it.</summary>
    public GroupAvatar? Avatar { get; init; }

    /// <summary>True if the avatar was uploaded instead of being a default picture.</summary>
    public bool CustomAvatar { get; init; }

    /// <summary>The cover photo, if Splitwise returned it.</summary>
    public GroupCoverPhoto? CoverPhoto { get; init; }

    /// <summary>A link others can open to join the group directly.</summary>
    public Uri? InviteLink { get; init; }
}
