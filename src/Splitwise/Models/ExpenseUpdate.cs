namespace Splitwise.Models;

/// <summary>
/// Changes to an expense. Only the properties you set are sent; the others stay unchanged.
/// </summary>
/// <remarks>
/// Setting <see cref="Shares"/> replaces all shares of the expense. A value cannot be cleared by setting it to null,
/// because null means "unchanged".
/// </remarks>
public sealed record ExpenseUpdate
{
    /// <summary>
    /// The new total cost. At most 2 decimal places. Splitwise does not split a new cost again by itself: set
    /// <see cref="Shares"/> too, adding up to the new cost, or Splitwise rejects the update.
    /// </summary>
    public decimal? Cost { get; init; }

    /// <summary>The new description.</summary>
    public string? Description { get; init; }

    /// <summary>The new group, or 0 to move the expense out of its group.</summary>
    public long? GroupId { get; init; }

    /// <summary>
    /// New shares, replacing all existing ones. Paid shares and owed shares must add up to the same amount: to
    /// <see cref="Cost"/> if set, otherwise Splitwise checks them against the current cost.
    /// </summary>
    public IReadOnlyList<ExpenseShareRequest>? Shares { get; init; }

    /// <summary>The new currency code.</summary>
    public string? CurrencyCode { get; init; }

    /// <summary>The new date.</summary>
    public DateTimeOffset? Date { get; init; }

    /// <summary>The new notes.</summary>
    public string? Details { get; init; }

    /// <summary>The new subcategory ID.</summary>
    public long? CategoryId { get; init; }

    /// <summary>The new repeat interval.</summary>
    public RepeatInterval? RepeatInterval { get; init; }
}
