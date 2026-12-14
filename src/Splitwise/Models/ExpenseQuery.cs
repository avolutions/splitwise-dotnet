namespace Splitwise.Models;

/// <summary>
/// Filters for listing expenses. Every property is optional; null means no filter.
/// </summary>
public sealed record ExpenseQuery
{
    /// <summary>Only expenses in this group. When set, <see cref="FriendId"/> is ignored by Splitwise.</summary>
    public long? GroupId { get; init; }

    /// <summary>Only expenses between you and this user.</summary>
    public long? FriendId { get; init; }

    /// <summary>Only expenses that took place after this time.</summary>
    public DateTimeOffset? DatedAfter { get; init; }

    /// <summary>Only expenses that took place before this time.</summary>
    public DateTimeOffset? DatedBefore { get; init; }

    /// <summary>Only expenses changed after this time.</summary>
    public DateTimeOffset? UpdatedAfter { get; init; }

    /// <summary>Only expenses changed before this time.</summary>
    public DateTimeOffset? UpdatedBefore { get; init; }

    /// <summary>
    /// The most expenses per request. Splitwise's default is 20. For
    /// <see cref="IExpensesClient.ListAllAsync"/> this is the page size.
    /// </summary>
    public int? Limit { get; init; }

    /// <summary>How many expenses to skip. For <see cref="IExpensesClient.ListAllAsync"/> this is where it starts.</summary>
    public int? Offset { get; init; }
}
