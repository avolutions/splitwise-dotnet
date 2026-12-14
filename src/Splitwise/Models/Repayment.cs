namespace Splitwise.Models;

/// <summary>
/// An amount one user owes another because of an expense, in the expense's currency.
/// </summary>
public sealed record Repayment
{
    /// <summary>The ID of the user who owes.</summary>
    public required long From { get; init; }

    /// <summary>The ID of the user who is owed.</summary>
    public required long To { get; init; }

    /// <summary>The amount owed.</summary>
    public required decimal Amount { get; init; }
}
