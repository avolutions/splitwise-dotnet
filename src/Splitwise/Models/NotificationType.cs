namespace Splitwise.Models;

/// <summary>
/// What a notification is about. The values are Splitwise's type numbers.
/// </summary>
/// <remarks>
/// Splitwise may add types without warning. Those map to <see cref="Unknown"/>; the number is still in
/// <see cref="Notification.RawType"/>.
/// </remarks>
public enum NotificationType
{
    /// <summary>A type this version of the library does not know, or no type.</summary>
    Unknown = -1,

    /// <summary>An expense was added.</summary>
    ExpenseAdded = 0,

    /// <summary>An expense was updated.</summary>
    ExpenseUpdated = 1,

    /// <summary>An expense was deleted.</summary>
    ExpenseDeleted = 2,

    /// <summary>A comment was added.</summary>
    CommentAdded = 3,

    /// <summary>You were added to a group.</summary>
    AddedToGroup = 4,

    /// <summary>You were removed from a group.</summary>
    RemovedFromGroup = 5,

    /// <summary>A group was deleted.</summary>
    GroupDeleted = 6,

    /// <summary>A group's settings changed.</summary>
    GroupSettingsChanged = 7,

    /// <summary>You were added as a friend.</summary>
    AddedAsFriend = 8,

    /// <summary>You were removed as a friend.</summary>
    RemovedAsFriend = 9,

    /// <summary>News from Splitwise, usually with a link in <see cref="NotificationSource.Url"/>.</summary>
    News = 10,

    /// <summary>Debts were simplified.</summary>
    DebtSimplification = 11,

    /// <summary>A group was restored.</summary>
    GroupUndeleted = 12,

    /// <summary>An expense was restored.</summary>
    ExpenseUndeleted = 13,

    /// <summary>A group's balances were converted to another currency.</summary>
    GroupCurrencyConversion = 14,

    /// <summary>The balances with a friend were converted to another currency.</summary>
    FriendCurrencyConversion = 15,
}
