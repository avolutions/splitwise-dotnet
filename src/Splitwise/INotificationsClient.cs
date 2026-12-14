using Splitwise.Models;

namespace Splitwise;

/// <summary>
/// Notifications: the activity feed of the authenticated user.
/// </summary>
public interface INotificationsClient
{
    /// <summary>
    /// Lists recent notifications, newest first (<c>GET /get_notifications</c>).
    /// </summary>
    /// <param name="updatedAfter">Only notifications after this time. Null for all.</param>
    /// <param name="limit">The most notifications to return. Null or 0 for Splitwise's maximum.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The notifications.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is negative.</exception>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<IReadOnlyList<Notification>> ListAsync(DateTimeOffset? updatedAfter = null, int? limit = null, CancellationToken cancellationToken = default);
}
