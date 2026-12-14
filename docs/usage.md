# Using the client

## Creating a client

```csharp
// Personal API key
using var client = new SplitwiseClient("your-api-key");

// Options (see configuration.md)
using var client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "your-api-key", MaxRetries = 3 });

// Your own HttpClient: you dispose it, the Splitwise client never does
using var httpClient = new HttpClient();
using var client = new SplitwiseClient(httpClient, new SplitwiseClientOptions { ApiKey = "your-api-key" });
```

The client is thread-safe: create one and reuse it, for example as a singleton. The constructors validate the
options and copy them, so changing the options object afterwards has no effect.

Without an `HttpClient`, the client creates its own connection pool (connections are renewed every 15 minutes, so DNS
changes are picked up) and releases it in `Dispose()`. With your own `HttpClient`, the client adds the
`Authorization` and `User-Agent` headers before your client's handlers run, sends requests to `BaseAddress` from the
options (your client's `BaseAddress` is ignored), and both timeouts apply.

A request that exceeds `Timeout` throws a `TaskCanceledException` whose inner exception is a `TimeoutException`, the
same as `HttpClient` does. Canceling your `CancellationToken` throws an `OperationCanceledException` unchanged.

## Calling the API

The client groups the endpoints like the [API documentation](https://dev.splitwise.com/): `client.Users`,
`client.Groups`, `client.Friends`, `client.Expenses`, `client.Comments`, `client.Notifications` and `client.Other`.
Depend on `ISplitwiseClient` to replace the client in your own tests.

| Call | Endpoint |
|---|---|
| `client.Users.GetCurrentAsync()` | `GET /get_current_user` |
| `client.Users.GetAsync(id)` | `GET /get_user/{id}` |
| `client.Users.UpdateAsync(id, request)` | `POST /update_user/{id}` |
| `client.Groups.ListAsync()` | `GET /get_groups` |
| `client.Groups.GetAsync(id)` | `GET /get_group/{id}` |
| `client.Groups.CreateAsync(request)` | `POST /create_group` |
| `client.Groups.DeleteAsync(id)` | `POST /delete_group/{id}` |
| `client.Groups.UndeleteAsync(id)` | `POST /undelete_group/{id}` |
| `client.Groups.AddUserAsync(groupId, member)` | `POST /add_user_to_group` |
| `client.Groups.RemoveUserAsync(groupId, userId)` | `POST /remove_user_from_group` |
| `client.Friends.ListAsync()` | `GET /get_friends` |
| `client.Friends.GetAsync(id)` | `GET /get_friend/{id}` |
| `client.Friends.CreateAsync(request)` | `POST /create_friend` |
| `client.Friends.CreateManyAsync(requests)` | `POST /create_friends` |
| `client.Friends.DeleteAsync(id)` | `POST /delete_friend/{id}` |
| `client.Expenses.ListAsync(query)` | `GET /get_expenses` (one page) |
| `client.Expenses.ListAllAsync(query)` | `GET /get_expenses` (all pages, as `IAsyncEnumerable`) |
| `client.Expenses.GetAsync(id)` | `GET /get_expense/{id}` |
| `client.Expenses.CreateAsync(request)` | `POST /create_expense` |
| `client.Expenses.UpdateAsync(id, update)` | `POST /update_expense/{id}` |
| `client.Expenses.DeleteAsync(id)` | `POST /delete_expense/{id}` |
| `client.Expenses.UndeleteAsync(id)` | `POST /undelete_expense/{id}` |
| `client.Comments.ListAsync(expenseId)` | `GET /get_comments` |
| `client.Comments.CreateAsync(expenseId, content)` | `POST /create_comment` |
| `client.Comments.DeleteAsync(id)` | `POST /delete_comment/{id}` |
| `client.Notifications.ListAsync(updatedAfter, limit)` | `GET /get_notifications` |
| `client.Other.GetCurrenciesAsync()` | `GET /get_currencies` |
| `client.Other.GetCategoriesAsync()` | `GET /get_categories` |

```csharp
CurrentUser me = await client.Users.GetCurrentAsync();
Console.WriteLine($"{me.FirstName} ({me.Id}), default currency {me.DefaultCurrency}");

User other = await client.Users.GetAsync(12345);

// Only the properties you set are sent; everything else stays unchanged.
User updated = await client.Users.UpdateAsync(me.Id, new UpdateUserRequest { DefaultCurrency = "EUR" });
```

Groups:

```csharp
// Splitwise also lists a group with ID 0: the expenses outside any group.
IReadOnlyList<Group> groups = await client.Groups.ListAsync();

Group trip = await client.Groups.CreateAsync(new CreateGroupRequest
{
    Name = "Ski trip",
    GroupType = GroupType.Trip,
    Members = [GroupMemberRequest.ById(12345), GroupMemberRequest.ByEmail("alan@example.org", "Alan", "Turing")],
});

foreach (GroupMember member in trip.Members)
{
    Console.WriteLine($"{member.FirstName}: {string.Join(", ", member.Balance.Select(b => $"{b.Amount} {b.CurrencyCode}"))}");
}

await client.Groups.AddUserAsync(trip.Id, GroupMemberRequest.ById(67890));
await client.Groups.RemoveUserAsync(trip.Id, 67890); // fails if the user's balance is not zero
await client.Groups.DeleteAsync(trip.Id);            // UndeleteAsync restores it
```

Splitwise sometimes answers HTTP 200 with `"success": false` (for example when removing a user who still owes
money). The client checks this for you: such calls throw a `SplitwiseApiException` with Splitwise's message, so a
call that returns normally has succeeded.

Friends:

```csharp
foreach (Friend friend in await client.Friends.ListAsync())
{
    // Positive amounts: the friend owes you. Group balances only cover groups you share.
    Console.WriteLine($"{friend.FirstName}: {string.Join(", ", friend.Balance.Select(b => $"{b.Amount} {b.CurrencyCode}"))}");
}

// FirstName is needed if the person has no Splitwise account yet; Splitwise invites them.
Friend grace = await client.Friends.CreateAsync(new CreateFriendRequest { Email = "grace@example.com", FirstName = "Grace" });

IReadOnlyList<Friend> added = await client.Friends.CreateManyAsync(
[
    new CreateFriendRequest { Email = "alan@example.org", FirstName = "Alan", LastName = "Turing" },
    new CreateFriendRequest { Email = "existing_user@example.com" },
]);

await client.Friends.DeleteAsync(grace.Id);
```

If Splitwise reports an error for one of the users in `CreateManyAsync`, the call throws, even though the other users
may have been added. Call `ListAsync` to see the result.

Expenses:

```csharp
// One page: Splitwise returns the 20 newest unless you set Limit and Offset.
IReadOnlyList<Expense> latest = await client.Expenses.ListAsync();

// Every matching expense. Further pages are requested while you enumerate (100 per request unless Limit is set).
var query = new ExpenseQuery { GroupId = 391, DatedAfter = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero) };
await foreach (Expense expense in client.Expenses.ListAllAsync(query))
{
    if (expense.IsDeleted) continue;
    Console.WriteLine($"{expense.Date:d} {expense.Description}: {expense.Cost} {expense.CurrencyCode}");
    foreach (ExpenseShare share in expense.Users)
    {
        Console.WriteLine($"  {share.User?.FirstName ?? share.UserId.ToString()}: paid {share.PaidShare}, owes {share.OwedShare}");
    }
}

await client.Expenses.DeleteAsync(51023);   // UndeleteAsync restores it
```

Dates in filters are sent in UTC. With `GroupId` set, Splitwise ignores `FriendId`.

Creating and changing expenses:

```csharp
// Split equally between all members of a group, paid by you.
Expense brunch = await client.Expenses.CreateAsync(
    ExpenseRequest.SplitEqually(groupId: 391, cost: 25m, description: "Brunch") with { CurrencyCode = "EUR" });

// Explicit shares: paid shares and owed shares must each add up to the cost.
Expense taxi = await client.Expenses.CreateAsync(ExpenseRequest.ByShares(
    cost: 30m,
    description: "Taxi",
    shares:
    [
        ExpenseShareRequest.ById(54123, paidShare: 30m, owedShare: 10m),
        ExpenseShareRequest.ByEmail("neu@example.com", "Neu", "Yewzer", paidShare: 0m, owedShare: 20m),
    ]));

// Even split with exact cents: 10.00 for three is 3.34, 3.33 and 3.33. User 54123 paid.
var shares = ExpenseShareRequest.SplitEvenly(10m, paidByUserId: 54123, userIds: [54123, 67890, 13579]);
Expense pizza = await client.Expenses.CreateAsync(ExpenseRequest.ByShares(10m, "Pizza", shares, groupId: 391));

// Only the properties you set change. Setting Shares replaces all shares.
await client.Expenses.UpdateAsync(pizza.Id, new ExpenseUpdate { Description = "Pizza and drinks", Cost = 12m,
    Shares = ExpenseShareRequest.SplitEvenly(12m, 54123, [54123, 67890, 13579]) });
```

Amounts may have at most 2 decimal places, and shares that do not add up throw an `ArgumentException` before
anything is sent. Splitwise reports other problems as HTTP 200 with `errors`; the client throws a
`SplitwiseApiException` for those. Create and update requests are never retried, so an expense is never created
twice.

Comments:

```csharp
foreach (Comment comment in await client.Comments.ListAsync(expenseId))
{
    // CommentType.System marks the notes Splitwise writes when an expense changes.
    Console.WriteLine($"{comment.User?.FirstName ?? "Splitwise"} ({comment.CommentType}): {comment.Content}");
}

Comment question = await client.Comments.CreateAsync(expenseId, "Does this include the delivery fee?");
Comment deleted = await client.Comments.DeleteAsync(question.Id); // returns the comment, with DeletedAt set
```

Notifications, currencies and categories:

```csharp
// Newest first. Both filters are optional.
var recent = await client.Notifications.ListAsync(updatedAfter: DateTimeOffset.UtcNow.AddDays(-7), limit: 50);
foreach (Notification n in recent)
{
    // Content is HTML; RawType keeps Splitwise's number for types this library does not know yet.
    Console.WriteLine($"{n.CreatedAt:u} {n.Type} ({n.RawType}): {n.Content}");
}

IReadOnlyList<Currency> currencies = await client.Other.GetCurrenciesAsync();

// Expenses must use a subcategory, not a top-level category.
IReadOnlyList<Category> categories = await client.Other.GetCategoriesAsync();
Category cleaning = categories.SelectMany(c => c.Subcategories).First(c => c.Name == "Cleaning");
```

Models are immutable records in `Splitwise.Models`. IDs are `long`. Enum properties have an `Unknown` member, used
when Splitwise sends a value this version does not know yet, so new values never break your code.
