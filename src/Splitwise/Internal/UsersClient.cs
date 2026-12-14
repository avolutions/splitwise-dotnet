using System.Net.Http.Json;
using Splitwise.Internal.Json;
using Splitwise.Internal.Mapping;
using Splitwise.Models;

namespace Splitwise.Internal;

internal sealed class UsersClient(SplitwiseTransport transport) : IUsersClient
{
    public async Task<CurrentUser> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var response = await transport.SendAsync(
            () => Endpoints.Users.GetCurrent.CreateRequest(),
            SplitwiseJsonContext.Default.GetCurrentUserResponse,
            cancellationToken).ConfigureAwait(false);
        return UserMapper.ToModel(response.User ?? throw MappingErrors.Missing("response", "user"));
    }

    public async Task<User> GetAsync(long id, CancellationToken cancellationToken = default)
    {
        var response = await transport.SendAsync(
            () => Endpoints.Users.Get.CreateRequest(id),
            SplitwiseJsonContext.Default.GetUserResponse,
            cancellationToken).ConfigureAwait(false);
        return UserMapper.ToModel(response.User ?? throw MappingErrors.Missing("response", "user"));
    }

    public async Task<User> UpdateAsync(long id, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var body = UserMapper.ToDto(request);

        // The spec documents the updated user as the whole response body, not wrapped in {"user": ...}.
        var response = await transport.SendAsync(
            () => Endpoints.Users.Update.CreateRequest(id, JsonContent.Create(body, SplitwiseJsonContext.Default.UpdateUserRequest)),
            SplitwiseJsonContext.Default.User,
            cancellationToken).ConfigureAwait(false);
        return UserMapper.ToModel(response);
    }
}
