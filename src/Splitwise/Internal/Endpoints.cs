namespace Splitwise.Internal;

/// <summary>
/// The single registry of every Splitwise API endpoint, grouped like the API documentation: one nested class per
/// tag, named like the matching property of <see cref="ISplitwiseClient"/>.
/// </summary>
/// <remarks>
/// Resource clients build every request from an entry here. The endpoint coverage test compares this registry with
/// <c>openapi/splitwise.bundled.json</c> and fails if an endpoint is missing, unknown, or in the wrong group.
/// </remarks>
internal static class Endpoints
{
    internal static class Users
    {
        public static readonly Endpoint GetCurrent = new(HttpMethod.Get, "/get_current_user");
        public static readonly Endpoint Get = new(HttpMethod.Get, "/get_user/{id}");
        public static readonly Endpoint Update = new(HttpMethod.Post, "/update_user/{id}");
    }

    internal static class Groups
    {
        public static readonly Endpoint List = new(HttpMethod.Get, "/get_groups");
        public static readonly Endpoint Get = new(HttpMethod.Get, "/get_group/{id}");
        public static readonly Endpoint Create = new(HttpMethod.Post, "/create_group");
        public static readonly Endpoint Delete = new(HttpMethod.Post, "/delete_group/{id}");
        public static readonly Endpoint Undelete = new(HttpMethod.Post, "/undelete_group/{id}");
        public static readonly Endpoint AddUser = new(HttpMethod.Post, "/add_user_to_group");
        public static readonly Endpoint RemoveUser = new(HttpMethod.Post, "/remove_user_from_group");
    }

    internal static class Friends
    {
        public static readonly Endpoint List = new(HttpMethod.Get, "/get_friends");
        public static readonly Endpoint Get = new(HttpMethod.Get, "/get_friend/{id}");
        public static readonly Endpoint Create = new(HttpMethod.Post, "/create_friend");
        public static readonly Endpoint CreateMany = new(HttpMethod.Post, "/create_friends");
        public static readonly Endpoint Delete = new(HttpMethod.Post, "/delete_friend/{id}");
    }

    internal static class Expenses
    {
        public static readonly Endpoint List = new(HttpMethod.Get, "/get_expenses");
        public static readonly Endpoint Get = new(HttpMethod.Get, "/get_expense/{id}");
        public static readonly Endpoint Create = new(HttpMethod.Post, "/create_expense");
        public static readonly Endpoint Update = new(HttpMethod.Post, "/update_expense/{id}");
        public static readonly Endpoint Delete = new(HttpMethod.Post, "/delete_expense/{id}");
        public static readonly Endpoint Undelete = new(HttpMethod.Post, "/undelete_expense/{id}");
    }

    internal static class Comments
    {
        public static readonly Endpoint List = new(HttpMethod.Get, "/get_comments");
        public static readonly Endpoint Create = new(HttpMethod.Post, "/create_comment");
        public static readonly Endpoint Delete = new(HttpMethod.Post, "/delete_comment/{id}");
    }

    internal static class Notifications
    {
        public static readonly Endpoint List = new(HttpMethod.Get, "/get_notifications");
    }

    internal static class Other
    {
        public static readonly Endpoint GetCurrencies = new(HttpMethod.Get, "/get_currencies");
        public static readonly Endpoint GetCategories = new(HttpMethod.Get, "/get_categories");
    }
}
