using System.Net.Http.Json;
using Splitwise.Internal.Json;
using Splitwise.Internal.Mapping;
using Splitwise.Models;

namespace Splitwise.Internal;

internal sealed class FriendsClient(SplitwiseTransport transport) : IFriendsClient
{
    public async Task<IReadOnlyList<Friend>> ListAsync(CancellationToken cancellationToken = default)
    {
        var response = await transport.SendAsync(
            () => Endpoints.Friends.List.CreateRequest(),
            SplitwiseJsonContext.Default.GetFriendsResponse,
            cancellationToken).ConfigureAwait(false);
        return response.Friends?.Select(FriendMapper.ToModel).ToList() ?? [];
    }

    public async Task<Friend> GetAsync(long id, CancellationToken cancellationToken = default)
    {
        var response = await transport.SendAsync(
            () => Endpoints.Friends.Get.CreateRequest(id),
            SplitwiseJsonContext.Default.GetFriendResponse,
            cancellationToken).ConfigureAwait(false);
        return FriendMapper.ToModel(response.Friend ?? throw MappingErrors.Missing("response", "friend"));
    }

    public async Task<Friend> CreateAsync(CreateFriendRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var body = FriendMapper.ToDto(request);

        var response = await transport.SendAsync(
            () => Endpoints.Friends.Create.CreateRequest(content: JsonContent.Create(body, SplitwiseJsonContext.Default.CreateFriendRequest)),
            SplitwiseJsonContext.Default.CreateFriendResponse,
            cancellationToken).ConfigureAwait(false);
        return FriendMapper.ToModel(response.Friend ?? throw MappingErrors.Missing("response", "friend"));
    }

    public async Task<IReadOnlyList<Friend>> CreateManyAsync(IReadOnlyList<CreateFriendRequest> requests, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requests);
        var body = FriendMapper.ToBody(requests);

        // Errors for single users arrive in "errors" next to the users that were added; the transport throws then.
        var response = await transport.SendAsync(
            () => Endpoints.Friends.CreateMany.CreateRequest(content: JsonBody.Create(body)),
            SplitwiseJsonContext.Default.CreateFriendsResponse,
            cancellationToken).ConfigureAwait(false);
        return response.Users?.Select(FriendMapper.ToModel).ToList() ?? [];
    }

    // A failure arrives as HTTP 200 with "success": false; the transport turns that into an exception.
    public Task DeleteAsync(long id, CancellationToken cancellationToken = default) =>
        transport.SendAsync(() => Endpoints.Friends.Delete.CreateRequest(id), cancellationToken);
}
