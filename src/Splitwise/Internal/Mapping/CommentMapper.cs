using Splitwise.Models;
using Dto = Splitwise.Generated;

namespace Splitwise.Internal.Mapping;

/// <summary>
/// Maps the generated comment DTOs to the public models.
/// </summary>
internal static class CommentMapper
{
    public static Comment ToModel(Dto.Comment dto) => new()
    {
        Id = dto.Id ?? throw MappingErrors.Missing("comment", "id"),
        Content = dto.Content ?? "",
        CommentType = dto.Comment_type switch
        {
            "System" => CommentType.System,
            "User" => CommentType.User,
            _ => CommentType.Unknown,
        },
        RelationType = dto.Relation_type switch
        {
            "ExpenseComment" => CommentRelationType.Expense,
            _ => CommentRelationType.Unknown,
        },
        RelationId = dto.Relation_id ?? 0,
        CreatedAt = dto.Created_at,
        DeletedAt = dto.Deleted_at,
        User = dto.User is { } user
            ? new CommentUser
            {
                Id = user.Id ?? throw MappingErrors.Missing("comment user", "id"),
                FirstName = user.First_name ?? "",
                LastName = user.Last_name,
                Picture = UserMapper.ToUri(user.Picture?.Medium),
            }
            : null,
    };
}
