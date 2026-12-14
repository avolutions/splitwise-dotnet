namespace Splitwise.Models;

/// <summary>
/// A comment on an expense.
/// </summary>
public sealed record Comment
{
    /// <summary>The comment's ID.</summary>
    public required long Id { get; init; }

    /// <summary>The text.</summary>
    public required string Content { get; init; }

    /// <summary>Whether a user or Splitwise wrote the comment.</summary>
    public CommentType CommentType { get; init; }

    /// <summary>What the comment belongs to.</summary>
    public CommentRelationType RelationType { get; init; }

    /// <summary>The ID of what the comment belongs to, for example the expense ID.</summary>
    public long RelationId { get; init; }

    /// <summary>When the comment was written.</summary>
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When the comment was deleted, or null if it was not.</summary>
    public DateTimeOffset? DeletedAt { get; init; }

    /// <summary>True if the comment was deleted.</summary>
    public bool IsDeleted => DeletedAt is not null;

    /// <summary>The author, if Splitwise returned it.</summary>
    public CommentUser? User { get; init; }
}
