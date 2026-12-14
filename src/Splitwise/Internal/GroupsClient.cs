using System.Net.Http.Json;
using Splitwise.Internal.Json;
using Splitwise.Internal.Mapping;
using Splitwise.Models;

namespace Splitwise.Internal;

internal sealed class GroupsClient(SplitwiseTransport transport) : IGroupsClient
{
    public async Task<IReadOnlyList<Group>> ListAsync(CancellationToken cancellationToken = default)
    {
        var response = await transport.SendAsync(
            () => Endpoints.Groups.List.CreateRequest(),
            SplitwiseJsonContext.Default.GetGroupsResponse,
            cancellationToken).ConfigureAwait(false);
        return response.Groups?.Select(GroupMapper.ToModel).ToList() ?? [];
    }

    public async Task<Group> GetAsync(long id, CancellationToken cancellationToken = default)
    {
        var response = await transport.SendAsync(
            () => Endpoints.Groups.Get.CreateRequest(id),
            SplitwiseJsonContext.Default.GetGroupResponse,
            cancellationToken).ConfigureAwait(false);
        return GroupMapper.ToModel(response.Group ?? throw MappingErrors.Missing("response", "group"));
    }

    public async Task<Group> CreateAsync(CreateGroupRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var body = GroupMapper.ToBody(request);

        var response = await transport.SendAsync(
            () => Endpoints.Groups.Create.CreateRequest(content: JsonBody.Create(body)),
            SplitwiseJsonContext.Default.CreateGroupResponse,
            cancellationToken).ConfigureAwait(false);
        return GroupMapper.ToModel(response.Group ?? throw MappingErrors.Missing("response", "group"));
    }

    // A failure arrives as HTTP 200 with "success": false; the transport turns that into an exception.
    public Task DeleteAsync(long id, CancellationToken cancellationToken = default) =>
        transport.SendAsync(
            () => Endpoints.Groups.Delete.CreateRequest(id),
            SplitwiseJsonContext.Default.DeleteGroupResponse,
            cancellationToken);

    public Task UndeleteAsync(long id, CancellationToken cancellationToken = default) =>
        transport.SendAsync(
            () => Endpoints.Groups.Undelete.CreateRequest(id),
            SplitwiseJsonContext.Default.UndeleteGroupResponse,
            cancellationToken);

    public async Task<User?> AddUserAsync(long groupId, GroupMemberRequest member, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(member);
        var body = GroupMapper.ToBody(groupId, member);

        var response = await transport.SendAsync(
            () => Endpoints.Groups.AddUser.CreateRequest(content: JsonBody.Create(body)),
            SplitwiseJsonContext.Default.AddUserToGroupResponse,
            cancellationToken).ConfigureAwait(false);
        return response.User is { Id: not null } user ? UserMapper.ToModel(user) : null;
    }

    public Task RemoveUserAsync(long groupId, long userId, CancellationToken cancellationToken = default)
    {
        var body = new Generated.RemoveUserFromGroupRequest { Group_id = groupId, User_id = userId };
        return transport.SendAsync(
            () => Endpoints.Groups.RemoveUser.CreateRequest(content: JsonContent.Create(body, SplitwiseJsonContext.Default.RemoveUserFromGroupRequest)),
            SplitwiseJsonContext.Default.RemoveUserFromGroupResponse,
            cancellationToken);
    }
}
