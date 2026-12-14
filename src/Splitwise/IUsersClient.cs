using Splitwise.Models;

namespace Splitwise;

/// <summary>
/// Users: the authenticated user and other users.
/// </summary>
public interface IUsersClient
{
    /// <summary>
    /// Gets the authenticated user (<c>GET /get_current_user</c>).
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The authenticated user, with their settings.</returns>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<CurrentUser> GetCurrentAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets another user (<c>GET /get_user/{id}</c>).
    /// </summary>
    /// <param name="id">The user's ID.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The user.</returns>
    /// <exception cref="SplitwiseNotFoundException">The user does not exist or is not visible to you.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<User> GetAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates a user (<c>POST /update_user/{id}</c>). Only the properties set in <paramref name="request"/> change.
    /// </summary>
    /// <param name="id">The user's ID: yourself, or a user without an account you created.</param>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The updated user.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is null.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<User> UpdateAsync(long id, UpdateUserRequest request, CancellationToken cancellationToken = default);
}
