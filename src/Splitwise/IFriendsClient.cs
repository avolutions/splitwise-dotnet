using Splitwise.Models;

namespace Splitwise;

/// <summary>
/// Friends: list, read, add and remove friends.
/// </summary>
public interface IFriendsClient
{
    /// <summary>
    /// Lists your friends (<c>GET /get_friends</c>).
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>Your friends, with balances. Group balances only cover groups you share with each friend.</returns>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<IReadOnlyList<Friend>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a friend (<c>GET /get_friend/{id}</c>).
    /// </summary>
    /// <param name="id">The friend's user ID.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The friend.</returns>
    /// <exception cref="SplitwiseNotFoundException">The user does not exist or is not your friend.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<Friend> GetAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a friend by email address (<c>POST /create_friend</c>). Splitwise invites them if they have no account.
    /// </summary>
    /// <param name="request">The user to add.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The new friend.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is null.</exception>
    /// <exception cref="ArgumentException">The email address is empty.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<Friend> CreateAsync(CreateFriendRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds several friends at once (<c>POST /create_friends</c>).
    /// </summary>
    /// <param name="requests">The users to add.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The new friends.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="requests"/> or one of its items is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="requests"/> is empty, or an email address is empty.</exception>
    /// <exception cref="SplitwiseApiException">
    /// Splitwise rejected the request or reported an error for any of the users. Some users may have been added
    /// anyway: call <see cref="ListAsync"/> to see the result.
    /// </exception>
    Task<IReadOnlyList<Friend>> CreateManyAsync(IReadOnlyList<CreateFriendRequest> requests, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ends the friendship with a user (<c>POST /delete_friend/{id}</c>).
    /// </summary>
    /// <param name="id">The friend's user ID.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request or reported that it failed.</exception>
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);
}
