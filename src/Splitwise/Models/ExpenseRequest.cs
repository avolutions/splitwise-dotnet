namespace Splitwise.Models;

/// <summary>
/// A new expense.
/// </summary>
/// <remarks>
/// Create one with <see cref="SplitEqually"/> or <see cref="ByShares"/>, then set the optional properties with
/// <c>with</c>: <c>ExpenseRequest.SplitEqually(391, 25m, "Brunch") with { CurrencyCode = "EUR" }</c>.
/// </remarks>
public sealed record ExpenseRequest
{
    private ExpenseRequest()
    {
    }

    /// <summary>The total cost. At most 2 decimal places.</summary>
    public decimal Cost { get; private init; }

    /// <summary>A short description, for example <c>Brunch</c>.</summary>
    public string Description { get; private init; } = "";

    /// <summary>The group's ID, or 0 for an expense outside any group (only possible with shares).</summary>
    public long GroupId { get; private init; }

    /// <summary>True if the cost is split equally between the group's members, with you as the payer.</summary>
    public bool SplitsEqually { get; private init; }

    /// <summary>Each user's paid and owed share. Empty when <see cref="SplitsEqually"/> is true.</summary>
    public IReadOnlyList<ExpenseShareRequest> Shares { get; private init; } = [];

    /// <summary>The currency code, for example <c>EUR</c>. Null for your default currency.</summary>
    public string? CurrencyCode { get; init; }

    /// <summary>When the expense took place. Null for now.</summary>
    public DateTimeOffset? Date { get; init; }

    /// <summary>Notes.</summary>
    public string? Details { get; init; }

    /// <summary>A subcategory ID from <see cref="IOtherClient.GetCategoriesAsync"/>.</summary>
    public long? CategoryId { get; init; }

    /// <summary>How often the expense recurs. Null for not at all.</summary>
    public RepeatInterval? RepeatInterval { get; init; }

    /// <summary>
    /// An expense in a group, split equally between all its members, paid by you.
    /// </summary>
    /// <param name="groupId">The group's ID.</param>
    /// <param name="cost">The total cost.</param>
    /// <param name="description">A short description.</param>
    /// <exception cref="ArgumentException"><paramref name="description"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="groupId"/> or <paramref name="cost"/> is not positive, or the cost has more than 2 decimal places.
    /// </exception>
    public static ExpenseRequest SplitEqually(long groupId, decimal cost, string description)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(groupId);
        return new() { GroupId = groupId, Cost = CheckCost(cost), Description = CheckDescription(description), SplitsEqually = true };
    }

    /// <summary>
    /// An expense with explicit shares. Paid shares and owed shares must each add up to the cost.
    /// </summary>
    /// <param name="cost">The total cost.</param>
    /// <param name="description">A short description.</param>
    /// <param name="shares">Each user's share, see <see cref="ExpenseShareRequest.SplitEvenly"/>.</param>
    /// <param name="groupId">The group's ID, or 0 for an expense outside any group.</param>
    /// <exception cref="ArgumentNullException"><paramref name="shares"/> or one of its items is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="description"/> is empty, <paramref name="shares"/> is empty, or the shares do not add up to the cost.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="cost"/> is not positive or has more than 2 decimal places, or <paramref name="groupId"/> is negative.
    /// </exception>
    public static ExpenseRequest ByShares(decimal cost, string description, IReadOnlyList<ExpenseShareRequest> shares, long groupId = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(groupId);
        CheckCost(cost);
        CheckShares(shares, cost, nameof(shares));
        return new() { Cost = cost, Description = CheckDescription(description), Shares = [.. shares], GroupId = groupId };
    }

    internal static decimal CheckCost(decimal cost, string paramName = "cost")
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cost, paramName);
        if (decimal.Round(cost, 2) != cost)
        {
            throw new ArgumentOutOfRangeException(paramName, cost, "The cost may have at most 2 decimal places.");
        }
        return cost;
    }

    internal static string CheckDescription(string description, string paramName = "description")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description, paramName);
        return description;
    }

    /// <summary>Checks that the shares are complete and add up: to <paramref name="cost"/> if given, else to each other.</summary>
    internal static void CheckShares(IReadOnlyList<ExpenseShareRequest> shares, decimal? cost, string paramName)
    {
        ArgumentNullException.ThrowIfNull(shares, paramName);
        if (shares.Count == 0)
        {
            throw new ArgumentException("At least one share is required.", paramName);
        }
        if (shares.Any(share => share is null))
        {
            throw new ArgumentNullException(paramName, "A share is null.");
        }

        var paid = shares.Sum(share => share.PaidShare);
        var owed = shares.Sum(share => share.OwedShare);
        if (cost is { } total && (paid != total || owed != total))
        {
            throw new ArgumentException($"The shares must add up to the cost {total}: paid shares add up to {paid}, owed shares to {owed}.", paramName);
        }
        if (paid != owed)
        {
            throw new ArgumentException($"Paid shares ({paid}) and owed shares ({owed}) must add up to the same amount.", paramName);
        }
    }
}
