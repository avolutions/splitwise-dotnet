using System.Text.Json.Nodes;
using Splitwise.Models;
using Dto = Splitwise.Generated;

namespace Splitwise.Internal.Mapping;

/// <summary>
/// Maps the generated friend DTOs to the public models, and friend requests to request bodies.
/// </summary>
internal static class FriendMapper
{
    public static Friend ToModel(Dto.Friend dto) => new()
    {
        Id = dto.Id ?? throw MappingErrors.Missing("friend", "id"),
        FirstName = dto.First_name ?? "",
        LastName = dto.Last_name,
        Email = dto.Email,
        RegistrationStatus = UserMapper.ToRegistrationStatus(dto.Registration_status),
        Picture = UserMapper.ToModel(dto.Picture),
        CustomPicture = dto.Custom_picture ?? false,
        Balance = ToBalances(dto.Balance),
        Groups = dto.Groups?.Select(g => new FriendGroupBalance
        {
            GroupId = g.Group_id ?? throw MappingErrors.Missing("friend group balance", "group_id"),
            Balance = ToBalances(g.Balance),
        }).ToList() ?? [],
        UpdatedAt = dto.Updated_at,
    };

    /// <summary>The body for <c>create_friend</c>: <c>user_email</c>, <c>user_first_name</c>, <c>user_last_name</c>.</summary>
    public static Dto.CreateFriendRequest ToDto(CreateFriendRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Email, nameof(request));
        return new()
        {
            User_email = request.Email,
            User_first_name = request.FirstName,
            User_last_name = request.LastName,
        };
    }

    /// <summary>
    /// The body for <c>create_friends</c>: every user flattened into <c>users__{index}__{property}</c> keys.
    /// </summary>
    public static JsonObject ToBody(IReadOnlyList<CreateFriendRequest> requests)
    {
        if (requests.Count == 0)
        {
            throw new ArgumentException("At least one friend is required.", nameof(requests));
        }

        var body = new JsonObject();
        for (var index = 0; index < requests.Count; index++)
        {
            var request = requests[index] ?? throw new ArgumentNullException(nameof(requests), $"Item {index} is null.");
            ArgumentException.ThrowIfNullOrWhiteSpace(request.Email, nameof(requests));
            var prefix = $"users__{index}__";
            if (request.FirstName is not null)
            {
                body[prefix + "first_name"] = request.FirstName;
            }
            if (request.LastName is not null)
            {
                body[prefix + "last_name"] = request.LastName;
            }
            body[prefix + "email"] = request.Email;
        }
        return body;
    }

    private static List<Balance> ToBalances(List<Dto.Balance>? balances) =>
        balances?.Select(b => BalanceMapper.ToModel(b.Currency_code, b.Amount, "balance")).ToList() ?? [];
}
