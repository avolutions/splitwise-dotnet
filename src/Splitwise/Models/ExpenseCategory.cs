namespace Splitwise.Models;

/// <summary>
/// The category of an expense, as Splitwise includes it with the expense.
/// </summary>
public sealed record ExpenseCategory
{
    /// <summary>The category's ID, see <see cref="IOtherClient.GetCategoriesAsync"/>.</summary>
    public required long Id { get; init; }

    /// <summary>The name, translated to the authenticated user's language.</summary>
    public required string Name { get; init; }
}
