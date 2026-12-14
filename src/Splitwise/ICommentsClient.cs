using Splitwise.Models;

namespace Splitwise;

/// <summary>
/// Comments: read, write and delete comments on expenses.
/// </summary>
public interface ICommentsClient
{
    /// <summary>
    /// Lists the comments on an expense (<c>GET /get_comments</c>).
    /// </summary>
    /// <param name="expenseId">The expense's ID.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The comments, including those Splitwise wrote when the expense changed.</returns>
    /// <exception cref="SplitwiseNotFoundException">The expense does not exist or is not visible to you.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<IReadOnlyList<Comment>> ListAsync(long expenseId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a comment to an expense (<c>POST /create_comment</c>).
    /// </summary>
    /// <param name="expenseId">The expense's ID.</param>
    /// <param name="content">The text.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The new comment.</returns>
    /// <exception cref="ArgumentException"><paramref name="content"/> is null, empty or white space.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<Comment> CreateAsync(long expenseId, string content, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a comment (<c>POST /delete_comment/{id}</c>).
    /// </summary>
    /// <param name="id">The comment's ID.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The deleted comment.</returns>
    /// <exception cref="SplitwiseNotFoundException">The comment does not exist or is not visible to you.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<Comment> DeleteAsync(long id, CancellationToken cancellationToken = default);
}
