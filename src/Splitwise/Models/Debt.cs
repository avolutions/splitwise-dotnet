namespace Splitwise.Models;

/// <summary>
/// An amount one user owes another.
/// </summary>
public sealed record Debt
{
    /// <summary>The ID of the user who owes.</summary>
    public required long From { get; init; }

    /// <summary>The ID of the user who is owed.</summary>
    public required long To { get; init; }

    /// <summary>The amount owed.</summary>
    public required decimal Amount { get; init; }

    /// <summary>The currency as an ISO 4217 code, for example <c>EUR</c>.</summary>
    public required string CurrencyCode { get; init; }
}
