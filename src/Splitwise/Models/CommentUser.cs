namespace Splitwise.Models;

/// <summary>
/// The author of a comment, as Splitwise includes it with the comment.
/// </summary>
public sealed record CommentUser
{
    /// <summary>The user's ID.</summary>
    public required long Id { get; init; }

    /// <summary>The first name.</summary>
    public required string FirstName { get; init; }

    /// <summary>The last name, if the user set one.</summary>
    public string? LastName { get; init; }

    /// <summary>The medium-size profile picture, if Splitwise returned it.</summary>
    public Uri? Picture { get; init; }
}
