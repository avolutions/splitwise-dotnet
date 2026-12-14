namespace Splitwise.Models;

/// <summary>
/// One user's part in an expense: what they paid and what they owe.
/// </summary>
public sealed record ExpenseShare
{
    /// <summary>The user's ID.</summary>
    public required long UserId { get; init; }

    /// <summary>The user's name and picture, if Splitwise returned them.</summary>
    public CommentUser? User { get; init; }

    /// <summary>What the user paid.</summary>
    public decimal PaidShare { get; init; }

    /// <summary>What the user's part of the cost is.</summary>
    public decimal OwedShare { get; init; }

    /// <summary><see cref="PaidShare"/> minus <see cref="OwedShare"/>: positive means others owe this user.</summary>
    public decimal NetBalance { get; init; }
}
