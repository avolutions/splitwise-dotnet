namespace Splitwise.Models;

/// <summary>
/// What a notification refers to, for example an expense.
/// </summary>
public sealed record NotificationSource
{
    /// <summary>The kind of object as Splitwise names it, for example <c>Expense</c>.</summary>
    public required string Type { get; init; }

    /// <summary>The object's ID.</summary>
    public long Id { get; init; }

    /// <summary>A link, for example for news.</summary>
    public Uri? Url { get; init; }
}
