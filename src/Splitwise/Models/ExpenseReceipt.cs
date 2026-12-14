namespace Splitwise.Models;

/// <summary>
/// The receipt picture of an expense.
/// </summary>
public sealed record ExpenseReceipt
{
    /// <summary>The large version, if there is a receipt.</summary>
    public Uri? Large { get; init; }

    /// <summary>The uploaded original, if there is a receipt.</summary>
    public Uri? Original { get; init; }
}
