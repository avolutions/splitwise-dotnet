using Splitwise.Models;

namespace Splitwise;

/// <summary>
/// Groups: list, read, create and delete groups, and manage their members.
/// </summary>
public interface IGroupsClient
{
    /// <summary>
    /// Lists your groups (<c>GET /get_groups</c>).
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>
    /// Your groups. Splitwise includes a group with ID 0 that holds the expenses outside any group.
    /// </returns>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<IReadOnlyList<Group>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a group (<c>GET /get_group/{id}</c>).
    /// </summary>
    /// <param name="id">The group's ID.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The group.</returns>
    /// <exception cref="SplitwiseNotFoundException">The group does not exist or is not visible to you.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<Group> GetAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a group (<c>POST /create_group</c>). You are added to it automatically.
    /// </summary>
    /// <param name="request">The new group.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The created group.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is null.</exception>
    /// <exception cref="ArgumentException">The name is empty, or the group type is <see cref="GroupType.Unknown"/>.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<Group> CreateAsync(CreateGroupRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a group with all its expenses (<c>POST /delete_group/{id}</c>). It can be restored with
    /// <see cref="UndeleteAsync"/>.
    /// </summary>
    /// <param name="id">The group's ID.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request or reported that it failed.</exception>
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Restores a deleted group (<c>POST /undelete_group/{id}</c>).
    /// </summary>
    /// <param name="id">The group's ID.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request or reported that it failed.</exception>
    Task UndeleteAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a user to a group (<c>POST /add_user_to_group</c>).
    /// </summary>
    /// <param name="groupId">The group's ID.</param>
    /// <param name="member">The user, by ID or by email address.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The added user, or null if Splitwise did not return them.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="member"/> is null.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request or reported that it failed.</exception>
    Task<User?> AddUserAsync(long groupId, GroupMemberRequest member, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a user from a group (<c>POST /remove_user_from_group</c>). Fails if the user's balance in the group
    /// is not zero.
    /// </summary>
    /// <param name="groupId">The group's ID.</param>
    /// <param name="userId">The user's ID.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request or reported that it failed.</exception>
    Task RemoveUserAsync(long groupId, long userId, CancellationToken cancellationToken = default);
}
