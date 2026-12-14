using Splitwise.Models;

namespace Splitwise;

/// <summary>
/// Expenses: list, read, create, change, delete and restore expenses and payments.
/// </summary>
public interface IExpensesClient
{
    /// <summary>
    /// Lists one page of your expenses, newest first (<c>GET /get_expenses</c>).
    /// </summary>
    /// <param name="query">Filters, page size and offset. Null for Splitwise's defaults (the 20 newest).</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The expenses on this page.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The limit or offset is negative.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<IReadOnlyList<Expense>> ListAsync(ExpenseQuery? query = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all matching expenses, requesting further pages as you enumerate (<c>GET /get_expenses</c>).
    /// </summary>
    /// <param name="query">
    /// Filters. <see cref="ExpenseQuery.Limit"/> is the page size (default 100), <see cref="ExpenseQuery.Offset"/> where
    /// to start.
    /// </param>
    /// <param name="cancellationToken">A token to cancel the requests.</param>
    /// <returns>The expenses, newest first. Enumeration stops after the first page with fewer expenses than the page size.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The page size is not positive, or the offset is negative.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected one of the requests.</exception>
    IAsyncEnumerable<Expense> ListAllAsync(ExpenseQuery? query = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets an expense (<c>GET /get_expense/{id}</c>).
    /// </summary>
    /// <param name="id">The expense's ID.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The expense.</returns>
    /// <exception cref="SplitwiseForbiddenException">
    /// The expense does not exist or is not visible to you: Splitwise answers both with HTTP 403.
    /// </exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<Expense> GetAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates an expense (<c>POST /create_expense</c>).
    /// </summary>
    /// <param name="request">
    /// The expense, from <see cref="ExpenseRequest.SplitEqually"/> or <see cref="ExpenseRequest.ByShares"/>.
    /// </param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The created expense.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is null.</exception>
    /// <exception cref="ArgumentException">The repeat interval is <see cref="RepeatInterval.Unknown"/>.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request or reported errors.</exception>
    Task<Expense> CreateAsync(ExpenseRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes an expense (<c>POST /update_expense/{id}</c>). Only the properties set in <paramref name="update"/>
    /// change; setting <see cref="ExpenseUpdate.Shares"/> replaces all shares.
    /// </summary>
    /// <param name="id">The expense's ID.</param>
    /// <param name="update">The changes.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The updated expense.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="update"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The update contains no changes, the shares do not add up, or a value is invalid (empty description, cost that
    /// is not positive or has more than 2 decimal places, negative group ID, unknown repeat interval).
    /// </exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request or reported errors.</exception>
    Task<Expense> UpdateAsync(long id, ExpenseUpdate update, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes an expense (<c>POST /delete_expense/{id}</c>). It can be restored with <see cref="UndeleteAsync"/>.
    /// </summary>
    /// <param name="id">The expense's ID.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <exception cref="SplitwiseApiException">
    /// Splitwise rejected the request or reported that it failed, for example because the expense was already deleted.
    /// </exception>
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Restores a deleted expense (<c>POST /undelete_expense/{id}</c>).
    /// </summary>
    /// <param name="id">The expense's ID.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request or reported that it failed.</exception>
    Task UndeleteAsync(long id, CancellationToken cancellationToken = default);
}
