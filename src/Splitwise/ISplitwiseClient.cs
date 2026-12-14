namespace Splitwise;

/// <summary>
/// The Splitwise API, grouped like the API documentation.
/// </summary>
/// <remarks>
/// Implemented by <see cref="SplitwiseClient"/>. Depend on this interface to replace the client in your own tests.
/// </remarks>
public interface ISplitwiseClient
{
    /// <summary>Users: the authenticated user and other users.</summary>
    IUsersClient Users { get; }

    /// <summary>Groups: list, read, create and delete groups, and manage their members.</summary>
    IGroupsClient Groups { get; }

    /// <summary>Friends: list, read, add and remove friends.</summary>
    IFriendsClient Friends { get; }

    /// <summary>Expenses: list, read, create, change, delete and restore expenses and payments.</summary>
    IExpensesClient Expenses { get; }

    /// <summary>Comments: read, write and delete comments on expenses.</summary>
    ICommentsClient Comments { get; }

    /// <summary>Notifications: the activity feed of the authenticated user.</summary>
    INotificationsClient Notifications { get; }

    /// <summary>Other: currencies and categories, the values expenses can use.</summary>
    IOtherClient Other { get; }
}
