namespace Splitwise.Models;

/// <summary>
/// What a comment belongs to.
/// </summary>
public enum CommentRelationType
{
    /// <summary>A value this version of the library does not know, or no value.</summary>
    Unknown = 0,

    /// <summary>An expense (<c>ExpenseComment</c>): <see cref="Comment.RelationId"/> is the expense ID.</summary>
    Expense,
}
