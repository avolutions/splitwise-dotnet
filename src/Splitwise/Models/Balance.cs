namespace Splitwise.Models;

/// <summary>
/// An amount of money in one currency. Positive means others owe this user; negative means this user owes.
/// </summary>
public sealed record Balance
{
    /// <summary>The currency as an ISO 4217 code, for example <c>EUR</c>.</summary>
    public required string CurrencyCode { get; init; }

    /// <summary>The amount.</summary>
    public required decimal Amount { get; init; }
}
