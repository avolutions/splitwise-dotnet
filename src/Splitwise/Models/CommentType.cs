namespace Splitwise.Models;

/// <summary>
/// Who wrote a comment.
/// </summary>
public enum CommentType
{
    /// <summary>A value this version of the library does not know, or no value.</summary>
    Unknown = 0,

    /// <summary>Written by Splitwise, for example to record that an expense changed.</summary>
    System,

    /// <summary>Written by a user.</summary>
    User,
}
