using Splitwise.Models;
using Dto = Splitwise.Generated;

namespace Splitwise.Internal.Mapping;

/// <summary>
/// Maps the generated notification DTOs to the public models.
/// </summary>
internal static class NotificationMapper
{
    public static Notification ToModel(Dto.Notification dto) => new()
    {
        Id = dto.Id ?? throw MappingErrors.Missing("notification", "id"),
        Type = dto.Type is { } type && Enum.IsDefined((NotificationType)type) && type >= 0
            ? (NotificationType)type
            : NotificationType.Unknown,
        RawType = dto.Type ?? -1,
        CreatedAt = dto.Created_at,
        CreatedBy = dto.Created_by,
        Source = dto.Source is { } source
            ? new NotificationSource { Type = source.Type ?? "", Id = source.Id ?? 0, Url = UserMapper.ToUri(source.Url) }
            : null,
        ImageUrl = UserMapper.ToUri(dto.Image_url),
        ImageShape = dto.Image_shape switch
        {
            "square" => NotificationImageShape.Square,
            "circle" => NotificationImageShape.Circle,
            _ => NotificationImageShape.Unknown,
        },
        Content = dto.Content ?? "",
    };
}
