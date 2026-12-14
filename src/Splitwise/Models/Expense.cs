namespace Splitwise.Models;

/// <summary>
/// An expense, or a payment between users (<see cref="Payment"/>).
/// </summary>
public sealed record Expense
{
    /// <summary>The expense's ID.</summary>
    public required long Id { get; init; }

    /// <summary>The group's ID, or null if the expense is not in a group.</summary>
    public long? GroupId { get; init; }

    /// <summary>The friendship's ID, or null if the expense is not between two friends.</summary>
    public long? FriendshipId { get; init; }

    /// <summary>The ID of the bundle the expense belongs to, if any.</summary>
    public long? ExpenseBundleId { get; init; }

    /// <summary>A short description, for example <c>Brunch</c>.</summary>
    public required string Description { get; init; }

    /// <summary>Notes.</summary>
    public string? Details { get; init; }

    /// <summary>The total cost.</summary>
    public required decimal Cost { get; init; }

    /// <summary>The currency code, for example <c>EUR</c>.</summary>
    public required string CurrencyCode { get; init; }

    /// <summary>When the expense took place. May differ from <see cref="CreatedAt"/>.</summary>
    public DateTimeOffset? Date { get; init; }

    /// <summary>True for a payment between users, false for an expense.</summary>
    public bool Payment { get; init; }

    /// <summary>For payments through an integrated service: whether that service confirmed it.</summary>
    public bool TransactionConfirmed { get; init; }

    /// <summary>The category, if Splitwise returned it.</summary>
    public ExpenseCategory? Category { get; init; }

    /// <summary>Each involved user's paid and owed share.</summary>
    public IReadOnlyList<ExpenseShare> Users { get; init; } = [];

    /// <summary>Who owes whom because of this expense.</summary>
    public IReadOnlyList<Repayment> Repayments { get; init; } = [];

    /// <summary>True if the expense recurs automatically.</summary>
    public bool Repeats { get; init; }

    /// <summary>How often the expense recurs.</summary>
    public RepeatInterval RepeatInterval { get; init; }

    /// <summary>For recurring expenses: whether involved users are reminded before the next occurrence.</summary>
    public bool EmailReminder { get; init; }

    /// <summary>For recurring expenses: how many days in advance the reminder is sent, as Splitwise reports it.</summary>
    public int? EmailReminderInAdvance { get; init; }

    /// <summary>For recurring expenses: when the next occurrence is.</summary>
    public DateTimeOffset? NextRepeat { get; init; }

    /// <summary>The number of comments.</summary>
    public int CommentsCount { get; init; }

    /// <summary>The comments, if Splitwise included them.</summary>
    public IReadOnlyList<Comment> Comments { get; init; } = [];

    /// <summary>The receipt picture, if Splitwise returned it.</summary>
    public ExpenseReceipt? Receipt { get; init; }

    /// <summary>When the expense was created on Splitwise.</summary>
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>Who created the expense.</summary>
    public User? CreatedBy { get; init; }

    /// <summary>When the expense was last changed.</summary>
    public DateTimeOffset? UpdatedAt { get; init; }

    /// <summary>Who last changed the expense.</summary>
    public User? UpdatedBy { get; init; }

    /// <summary>When the expense was deleted, or null if it was not.</summary>
    public DateTimeOffset? DeletedAt { get; init; }

    /// <summary>Who deleted the expense.</summary>
    public User? DeletedBy { get; init; }

    /// <summary>True if the expense was deleted.</summary>
    public bool IsDeleted => DeletedAt is not null;
}
