using System.Text.Json.Nodes;
using Splitwise.Internal.Json;
using Splitwise.Models;
using Dto = Splitwise.Generated;

namespace Splitwise.Internal.Mapping;

/// <summary>
/// Maps the generated group DTOs to the public models, and group requests to request bodies.
/// </summary>
internal static class GroupMapper
{
    public static Group ToModel(Dto.Group dto) => new()
    {
        Id = dto.Id ?? throw MappingErrors.Missing("group", "id"),
        Name = dto.Name ?? "",
        GroupType = ToGroupType(dto.Group_type),
        UpdatedAt = dto.Updated_at,
        SimplifyByDefault = dto.Simplify_by_default ?? false,
        Members = dto.Members?.Select(ToModel).ToList() ?? [],
        OriginalDebts = dto.Original_debts?.Select(ToModel).ToList() ?? [],
        SimplifiedDebts = dto.Simplified_debts?.Select(ToModel).ToList() ?? [],
        Avatar = dto.Avatar is { } avatar
            ? new GroupAvatar
            {
                Original = UserMapper.ToUri(avatar.Original),
                XxLarge = UserMapper.ToUri(avatar.Xxlarge),
                XLarge = UserMapper.ToUri(avatar.Xlarge),
                Large = UserMapper.ToUri(avatar.Large),
                Medium = UserMapper.ToUri(avatar.Medium),
                Small = UserMapper.ToUri(avatar.Small),
            }
            : null,
        CustomAvatar = dto.Custom_avatar ?? false,
        CoverPhoto = dto.Cover_photo is { } cover
            ? new GroupCoverPhoto { XxLarge = UserMapper.ToUri(cover.Xxlarge), XLarge = UserMapper.ToUri(cover.Xlarge) }
            : null,
        InviteLink = UserMapper.ToUri(dto.Invite_link),
    };

    public static GroupMember ToModel(Dto.Members dto) => new()
    {
        Id = dto.Id ?? throw MappingErrors.Missing("group member", "id"),
        FirstName = dto.First_name ?? "",
        LastName = dto.Last_name,
        Email = dto.Email,
        RegistrationStatus = UserMapper.ToRegistrationStatus(dto.Registration_status),
        Picture = UserMapper.ToModel(dto.Picture),
        CustomPicture = dto.Custom_picture ?? false,
        Balance = dto.Balance?.Select(b => new Balance
        {
            CurrencyCode = b.Currency_code ?? "",
            Amount = ToAmount(b.Amount, "balance"),
        }).ToList() ?? [],
    };

    public static Debt ToModel(Dto.Debt dto) => new()
    {
        From = dto.From ?? throw MappingErrors.Missing("debt", "from"),
        To = dto.To ?? throw MappingErrors.Missing("debt", "to"),
        Amount = ToAmount(dto.Amount, "debt"),
        CurrencyCode = dto.Currency_code ?? "",
    };

    public static GroupType ToGroupType(string? value) => value switch
    {
        "home" => GroupType.Home,
        "trip" => GroupType.Trip,
        "couple" => GroupType.Couple,
        "other" => GroupType.Other,
        "apartment" => GroupType.Apartment,
        "house" => GroupType.House,
        _ => GroupType.Unknown,
    };

    /// <summary>
    /// The body for <c>create_group</c>. Members are flattened into <c>users__{index}__{property}</c> keys.
    /// </summary>
    public static JsonObject ToBody(CreateGroupRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name, nameof(request));
        var body = new JsonObject { ["name"] = request.Name };
        if (request.GroupType is { } groupType)
        {
            body["group_type"] = ToWire(groupType)
                ?? throw new ArgumentException($"Group type {groupType} cannot be sent to Splitwise.", nameof(request));
        }
        if (request.SimplifyByDefault is { } simplify)
        {
            body["simplify_by_default"] = simplify;
        }

        for (var index = 0; index < request.Members.Count; index++)
        {
            var member = request.Members[index] ?? throw new ArgumentException($"Members[{index}] is null.", nameof(request));
            AddMember(body, member, $"users__{index}__");
        }
        return body;
    }

    /// <summary>
    /// The body for <c>add_user_to_group</c>: the group ID plus either <c>user_id</c> or the name and email.
    /// </summary>
    public static JsonObject ToBody(long groupId, GroupMemberRequest member)
    {
        var body = new JsonObject { ["group_id"] = groupId };
        AddMember(body, member, "");
        return body;
    }

    private static void AddMember(JsonObject body, GroupMemberRequest member, string prefix)
    {
        if (member.UserId is { } userId)
        {
            body[prefix + "user_id"] = userId;
            return;
        }

        body[prefix + "first_name"] = member.FirstName;
        if (member.LastName is not null)
        {
            body[prefix + "last_name"] = member.LastName;
        }
        body[prefix + "email"] = member.Email;
    }

    private static string? ToWire(GroupType groupType) => groupType switch
    {
        GroupType.Home => "home",
        GroupType.Trip => "trip",
        GroupType.Couple => "couple",
        GroupType.Other => "other",
        GroupType.Apartment => "apartment",
        GroupType.House => "house",
        _ => null,
    };

    private static decimal ToAmount(string? text, string objectName) =>
        text is null ? 0m
        : SplitwiseFormat.TryParseDecimal(text, out var amount) ? amount
        : throw MappingErrors.Invalid(objectName, "amount", text);
}
