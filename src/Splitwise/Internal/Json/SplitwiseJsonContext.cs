using System.Text.Json.Serialization;
using Splitwise.Generated;

namespace Splitwise.Internal.Json;

/// <summary>
/// Source-generated JSON metadata for every type the client reads or writes. No reflection-based serialization is
/// used anywhere, which keeps the library trimming and Native AOT compatible.
/// </summary>
/// <remarks>
/// Generated DTOs carry their JSON names in attributes; the snake_case policy applies to hand-written types.
/// </remarks>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    Converters = [typeof(DecimalStringConverter), typeof(DateTimeOffsetConverter)])]
// For endpoints that only report success: the body is checked for errors but not mapped to a type.
[JsonSerializable(typeof(System.Text.Json.JsonElement))]
[JsonSerializable(typeof(User))]
[JsonSerializable(typeof(GetCurrentUserResponse))]
[JsonSerializable(typeof(GetUserResponse))]
[JsonSerializable(typeof(UpdateUserRequest))]
[JsonSerializable(typeof(GetGroupsResponse))]
[JsonSerializable(typeof(GetGroupResponse))]
[JsonSerializable(typeof(CreateGroupRequest))]
[JsonSerializable(typeof(CreateGroupResponse))]
[JsonSerializable(typeof(CreateGroup400Response))]
[JsonSerializable(typeof(DeleteGroupResponse))]
[JsonSerializable(typeof(UndeleteGroupResponse))]
[JsonSerializable(typeof(AddUserToGroupRequest))]
[JsonSerializable(typeof(AddUserToGroupResponse))]
[JsonSerializable(typeof(RemoveUserFromGroupRequest))]
[JsonSerializable(typeof(RemoveUserFromGroupResponse))]
[JsonSerializable(typeof(GetFriendsResponse))]
[JsonSerializable(typeof(GetFriendResponse))]
[JsonSerializable(typeof(CreateFriendRequest))]
[JsonSerializable(typeof(CreateFriendResponse))]
[JsonSerializable(typeof(CreateFriendsRequest))]
[JsonSerializable(typeof(CreateFriendsResponse))]
[JsonSerializable(typeof(CreateFriends400Response))]
[JsonSerializable(typeof(DeleteFriendResponse))]
[JsonSerializable(typeof(GetCurrenciesResponse))]
[JsonSerializable(typeof(GetExpenseResponse))]
[JsonSerializable(typeof(GetExpensesResponse))]
[JsonSerializable(typeof(CreateExpenseResponse))]
[JsonSerializable(typeof(CreateExpense400Response))]
[JsonSerializable(typeof(UpdateExpenseResponse))]
[JsonSerializable(typeof(DeleteExpenseResponse))]
[JsonSerializable(typeof(UndeleteExpenseResponse))]
[JsonSerializable(typeof(GetCommentsResponse))]
[JsonSerializable(typeof(CreateCommentRequest))]
[JsonSerializable(typeof(CreateCommentResponse))]
[JsonSerializable(typeof(DeleteCommentResponse))]
[JsonSerializable(typeof(GetNotificationsResponse))]
[JsonSerializable(typeof(GetCategoriesResponse))]
internal sealed partial class SplitwiseJsonContext : JsonSerializerContext;
