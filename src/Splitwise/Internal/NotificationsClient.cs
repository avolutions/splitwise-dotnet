using System.Globalization;
using Splitwise.Internal.Json;
using Splitwise.Internal.Mapping;
using Splitwise.Models;

namespace Splitwise.Internal;

internal sealed class NotificationsClient(SplitwiseTransport transport) : INotificationsClient
{
    public async Task<IReadOnlyList<Notification>> ListAsync(DateTimeOffset? updatedAfter = null, int? limit = null, CancellationToken cancellationToken = default)
    {
        if (limit is { } value)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value, nameof(limit));
        }

        KeyValuePair<string, string?>[] query =
        [
            new("updated_after", updatedAfter is { } after ? SplitwiseFormat.FormatDateTime(after) : null),
            new("limit", limit?.ToString(CultureInfo.InvariantCulture)),
        ];
        var response = await transport.SendAsync(
            () => Endpoints.Notifications.List.CreateRequest(query: query),
            SplitwiseJsonContext.Default.GetNotificationsResponse,
            cancellationToken).ConfigureAwait(false);
        return response.Notifications?.Select(NotificationMapper.ToModel).ToList() ?? [];
    }
}
