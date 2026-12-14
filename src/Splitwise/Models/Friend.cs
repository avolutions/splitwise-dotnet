namespace Splitwise.Models;

/// <summary>
/// A friend of the authenticated user, with the balances between you.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Justification = "Friend is the Splitwise term. Visual Basic callers can still use it as [Friend].")]
public sealed record Friend : User
{
    /// <summary>
    /// The overall balance with this friend, one entry per currency. Positive means the friend owes you.
    /// </summary>
    public IReadOnlyList<Balance> Balance { get; init; } = [];

    /// <summary>The balance with this friend in each group you share.</summary>
    public IReadOnlyList<FriendGroupBalance> Groups { get; init; } = [];

    /// <summary>When the friendship or its balances last changed.</summary>
    public DateTimeOffset? UpdatedAt { get; init; }
}
