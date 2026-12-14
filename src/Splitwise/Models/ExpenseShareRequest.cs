namespace Splitwise.Models;

/// <summary>
/// One user's share in an expense you create or update: what they paid and what they owe.
/// </summary>
/// <remarks>
/// Create one with <see cref="ById"/> or <see cref="ByEmail"/>, or a whole list with <see cref="SplitEvenly"/>.
/// Amounts may have at most 2 decimal places.
/// </remarks>
public sealed record ExpenseShareRequest
{
    private ExpenseShareRequest()
    {
    }

    /// <summary>The ID of an existing user, if identified by ID.</summary>
    public long? UserId { get; private init; }

    /// <summary>The email address, if identified by email.</summary>
    public string? Email { get; private init; }

    /// <summary>The first name, if identified by email.</summary>
    public string? FirstName { get; private init; }

    /// <summary>The last name, if identified by email.</summary>
    public string? LastName { get; private init; }

    /// <summary>What the user paid.</summary>
    public decimal PaidShare { get; private init; }

    /// <summary>What the user owes.</summary>
    public decimal OwedShare { get; private init; }

    /// <summary>
    /// The share of an existing Splitwise user.
    /// </summary>
    /// <param name="userId">The user's ID.</param>
    /// <param name="paidShare">What the user paid.</param>
    /// <param name="owedShare">What the user owes.</param>
    /// <exception cref="ArgumentOutOfRangeException">An amount is negative or has more than 2 decimal places.</exception>
    public static ExpenseShareRequest ById(long userId, decimal paidShare, decimal owedShare) =>
        new() { UserId = userId, PaidShare = CheckAmount(paidShare), OwedShare = CheckAmount(owedShare) };

    /// <summary>
    /// The share of a user identified by email address. Splitwise invites them if they have no account.
    /// </summary>
    /// <param name="email">The email address.</param>
    /// <param name="firstName">The first name.</param>
    /// <param name="lastName">The last name.</param>
    /// <param name="paidShare">What the user paid.</param>
    /// <param name="owedShare">What the user owes.</param>
    /// <exception cref="ArgumentException">The email address or a name is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An amount is negative or has more than 2 decimal places.</exception>
    public static ExpenseShareRequest ByEmail(string email, string firstName, string lastName, decimal paidShare, decimal owedShare)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(lastName);
        return new()
        {
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            PaidShare = CheckAmount(paidShare),
            OwedShare = CheckAmount(owedShare),
        };
    }

    /// <summary>
    /// Splits a cost evenly between users, where one of them paid everything.
    /// </summary>
    /// <param name="cost">The total cost.</param>
    /// <param name="paidByUserId">The ID of the user who paid. If not in <paramref name="userIds"/>, they are added with nothing owed.</param>
    /// <param name="userIds">The IDs of the users who share the cost.</param>
    /// <returns>
    /// One share per user. Owed shares are rounded to cents, and the cents left over go to the first users, so they
    /// always add up to the cost exactly: 10.00 split three ways is 3.34, 3.33 and 3.33.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="userIds"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="userIds"/> is empty or contains a user twice.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="cost"/> is not positive or has more than 2 decimal places.</exception>
    public static IReadOnlyList<ExpenseShareRequest> SplitEvenly(decimal cost, long paidByUserId, IReadOnlyList<long> userIds)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cost);
        CheckAmount(cost, nameof(cost));
        if (userIds.Count == 0)
        {
            throw new ArgumentException("At least one user is required.", nameof(userIds));
        }
        if (userIds.Distinct().Count() != userIds.Count)
        {
            throw new ArgumentException("Each user may appear only once.", nameof(userIds));
        }

        var cents = (long)(cost * 100);
        var baseCents = cents / userIds.Count;
        var leftover = cents % userIds.Count;

        var shares = userIds
            .Select((userId, index) => ById(
                userId,
                userId == paidByUserId ? cost : 0m,
                (baseCents + (index < leftover ? 1 : 0)) / 100m))
            .ToList();
        if (!userIds.Contains(paidByUserId))
        {
            shares.Insert(0, ById(paidByUserId, cost, 0m));
        }
        return shares;
    }

    private static decimal CheckAmount(decimal amount, string paramName = "amount")
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount, paramName);
        if (decimal.Round(amount, 2) != amount)
        {
            throw new ArgumentOutOfRangeException(paramName, amount, "Amounts may have at most 2 decimal places.");
        }
        return amount;
    }
}
