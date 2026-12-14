# Splitwise .NET client

An **unofficial** .NET client library for the [Splitwise API v3.0](https://dev.splitwise.com/).

This project is not affiliated with, endorsed by, or supported by Splitwise, Inc. Using the Splitwise API
means accepting the [Splitwise API Terms of Use](https://dev.splitwise.com/#section/Terms-of-Use).

> **Status: work in progress.** All 27 endpoints work (see Calling the API). This README
> describes what works today and is updated as features land.

## Creating a client

```csharp
// Personal API key
using var client = new SplitwiseClient("your-api-key");

// Options (see Configuration)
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

Available today:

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

## OAuth

A personal API key only gives access to your own account. To act for other Splitwise users, register your app at
<https://secure.splitwise.com/apps> (with its redirect URI) and use the OAuth 2 authorization code flow:

```csharp
using var oauth = new SplitwiseOAuth(clientId, clientSecret);

// 1. Send the user to Splitwise. Keep the state (for example in the session) to check it later.
string state = SplitwiseOAuth.CreateState();
Uri loginUrl = oauth.GetAuthorizationUrl(new Uri("https://app.example.com/callback"), state);

// 2. Splitwise redirects to https://app.example.com/callback?code=...&state=...
//    Reject the request unless state matches the value you kept.

// 3. Exchange the code for an access token and use it.
SplitwiseAccessToken token = await oauth.ExchangeCodeAsync(code, new Uri("https://app.example.com/callback"));
using var client = new SplitwiseClient(new SplitwiseClientOptions { TokenProvider = new StaticTokenProvider(token.AccessToken) });
```

- The client ID and secret are sent to the token endpoint with HTTP Basic authentication; the secret never appears
  in URLs, exception messages or `ToString()` output. `SplitwiseAccessToken.ToString()` hides the tokens too.
- A rejected exchange throws `SplitwiseOAuthException` with the OAuth `Error` code (for example `invalid_grant`) and
  `ErrorDescription`.
- Store tokens as carefully as passwords. To load them per user or from a store, implement
  `ISplitwiseTokenProvider`; the client asks it for the token on every request.
- `SplitwiseOAuth(clientId, clientSecret, httpClient)` uses an `HttpClient` you own.

## Configuration

`SplitwiseClientOptions` holds the settings for a client:

| Option | Default | Meaning |
|---|---|---|
| `ApiKey` | none | A personal API key from [secure.splitwise.com/apps](https://secure.splitwise.com/apps). |
| `TokenProvider` | none | An `ISplitwiseTokenProvider` that supplies OAuth 2 access tokens, called once per request. `StaticTokenProvider` wraps a fixed token. |
| `BaseAddress` | `https://secure.splitwise.com/api/v3.0/` | The API address. |
| `Timeout` | 100 seconds | Timeout per request. `Timeout.InfiniteTimeSpan` disables it. |
| `MaxRetries` | 2 | Retries of GET requests after HTTP 429, HTTP 503 or a transient network error. Other methods are never retried. |
| `UserAgent` | package name and version | The `User-Agent` header. |

Set exactly one of `ApiKey` and `TokenProvider`. `Validate()` checks the options and throws an `ArgumentException`
naming the invalid option:

```csharp
var options = new SplitwiseClientOptions { ApiKey = "your-api-key" };
options.Validate();

var oauthOptions = new SplitwiseClientOptions { TokenProvider = new StaticTokenProvider(accessToken) };
```

## Errors

Every rejected request throws a `SplitwiseApiException` (a subclass of `HttpRequestException`) with:

- `StatusCode`: the HTTP status. Splitwise reports failed writes as HTTP 200 with an `errors` object, or with
  `"success": false`; those throw too, with `StatusCode` 200.
- `Errors`: all error messages, flattened into readable text. Messages about a request field are prefixed with its
  name, for example `cost: must be positive`.
- `FieldErrors`: messages per request field, for example `FieldErrors["cost"]`. General messages are only in
  `Errors`.
- `RawResponse`: the response body, cut off after 4096 characters.

A response that cannot be read (an empty body, invalid JSON, or JSON of an unexpected shape) also throws a
`SplitwiseApiException`, with the reading error as `InnerException`.

### Retries

GET requests are retried up to `MaxRetries` times (default 2) after HTTP 429, HTTP 503 or a network error. The
client waits as long as the `Retry-After` header asks (seconds or a date); without the header it waits about 1 second,
then 2, then 4, with a little randomness. Write requests (POST) are never retried, so nothing is created twice.

If the server asks for a longer wait than `Timeout`, the client does not wait: it throws
`SplitwiseRateLimitException` right away, with `RetryAfter` set, so you can decide what to do. Timeouts are not
retried. Every attempt has its own timeout, and canceling your `CancellationToken` also stops a running wait.
After the last retry, the last error is thrown.

Specific statuses have their own subclass: `SplitwiseAuthenticationException` (401), `SplitwiseForbiddenException`
(403), `SplitwiseNotFoundException` (404) and `SplitwiseRateLimitException` (429, with `RetryAfter`). For an expense
that does not exist, Splitwise answers 403, so `GetAsync` throws `SplitwiseForbiddenException` there.

## Dependency injection

The package `Avolutions.Splitwise.Extensions.DependencyInjection` registers the client with `IHttpClientFactory`:

```csharp
// From configuration (appsettings.json, environment variables, user secrets, ...)
builder.Services.AddSplitwiseClient(builder.Configuration.GetSection("Splitwise"));

// Or in code
builder.Services.AddSplitwiseClient(options => options.ApiKey = apiKey);
```

```json
{
  "Splitwise": {
    "Timeout": "00:00:30",
    "MaxRetries": 2
  }
}
```

Keep the API key out of `appsettings.json`: set the environment variable `Splitwise__ApiKey`, or use
`dotnet user-secrets set Splitwise:ApiKey <key>`. The keys are `ApiKey`, `BaseAddress`, `Timeout`, `MaxRetries` and
`UserAgent`; missing keys keep their defaults. With both overloads you can pass code that runs after the configuration
was applied: `AddSplitwiseClient(section, options => options.MaxRetries = 0)`.

Then inject `ISplitwiseClient` (or `SplitwiseClient`):

```csharp
public sealed class BalanceService(ISplitwiseClient splitwise)
{
    public Task<IReadOnlyList<Friend>> FriendsAsync(CancellationToken ct) => splitwise.Friends.ListAsync(ct);
}
```

- The options are validated when the host starts, so a missing API key or an unreadable setting stops the
  application right away, not at the first call. Error messages name the setting but never show its value.
- For OAuth, register your `ISplitwiseTokenProvider` as a singleton and leave `ApiKey` unset: the client uses the
  registered provider.
- `AddSplitwiseClient` returns the `IHttpClientBuilder` of the named client `Splitwise`, so you can add your own
  handlers. They run after the client has added the `Authorization` header. If you add a resilience handler (for
  example `AddStandardResilienceHandler()`), set `MaxRetries = 0` so requests are not retried twice.
- `HttpClient.Timeout` is turned off for this client; `SplitwiseClientOptions.Timeout` applies to every attempt.

The `samples/WorkerWithDi` project shows a complete host: run it with `Splitwise__ApiKey` set.

## Tracing and metrics

The client publishes an `ActivitySource` and a `Meter`, both named `Splitwise`. Add them to OpenTelemetry like this:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource("Splitwise").AddHttpClientInstrumentation())
    .WithMetrics(metrics => metrics.AddMeter("Splitwise"));
```

Every API call creates one activity, named like `GET /get_expense/{id}`, that covers all retries; the HTTP requests
of each attempt appear as its children if HTTP tracing is enabled. Tags:

| Tag | Example |
|---|---|
| `http.request.method` | `GET` |
| `url.template` | `/get_expense/{id}` (the path from the API documentation, never an actual ID or query) |
| `http.response.status_code` | `200` (missing after a network error) |
| `splitwise.retry_count` | `1` |
| `error.type` | `Splitwise.SplitwiseNotFoundException` (only if the call failed; the activity status is then `Error`) |

Each retry adds a `splitwise.retry` event with the attempt number, the reason (`429`, `503` or `network_error`) and
the wait in seconds.

Metrics:

| Instrument | Type | Tags |
|---|---|---|
| `splitwise.client.operation.duration` | Histogram, seconds, including retries and waits | method, `url.template`, status code, `error.type` |
| `splitwise.client.retries` | Counter | method, `url.template`, `splitwise.retry.reason` |

API keys, tokens, request and response bodies, and error messages are never recorded: error messages can contain
names or email addresses.

## Packages

| Package | Contents |
|---|---|
| `Avolutions.Splitwise` | The client library. No runtime dependencies besides .NET. |
| `Avolutions.Splitwise.Extensions.DependencyInjection` | `AddSplitwiseClient` for `Microsoft.Extensions.DependencyInjection` and `IHttpClientFactory` (see Dependency injection). Depends on `Microsoft.Extensions.Http` and `Microsoft.Extensions.Configuration.Abstractions`. |

Both target `net10.0` and are trimming and Native AOT compatible. Packages are attached to the
[GitHub releases](https://github.com/avolutions/splitwise-dotnet/releases); they are not published to a NuGet feed.

## Building and testing

Requirements: the .NET SDK version pinned in `global.json` (currently 10.0.405).

```sh
dotnet build -warnaserror
dotnet test
```

Warnings are errors, and analyzers run at the `latest-recommended` level.

The contract tests in `tests/Splitwise.Tests/Contract` check every endpoint against `openapi/splitwise.bundled.json`:
the request must use the documented method and path, a response built from the documented schema must be readable,
the response examples of the spec must succeed or fail as documented, and every documented error status must throw its
exception type (for example 404 → `SplitwiseNotFoundException`).

CI also publishes `samples/ConsoleNoDi` with Native AOT, so trimming or AOT warnings in the library fail the build.
Publishing it locally on Windows needs the "Desktop development with C++" workload of Visual Studio.

### Integration tests

The tests in `tests/Splitwise.IntegrationTests` call the live API and are skipped unless `SPLITWISE_API_KEY` is set:

```sh
export SPLITWISE_API_KEY=<your key>          # PowerShell: $env:SPLITWISE_API_KEY = "<your key>"
dotnet test --project tests/Splitwise.IntegrationTests
```

- `ReadOnlyTests` read every list and single item (users, groups, friends, expenses with paging, notifications,
  currencies, categories) and check error handling with an unknown expense and an invalid key. `update_user` is
  called with your own first name, so nothing changes.
- `RoundTripTests` create a group named `splitwise-dotnet test <time>`, delete and restore it, add an expense, update
  it, comment on it, delete and restore it, and finally delete the group. The group is deleted even if a step fails.
  It stays in your account's deleted groups.
- `OAuthTests` run only with `SPLITWISE_CLIENT_ID` and `SPLITWISE_CLIENT_SECRET` set. They send an invalid code to
  the token endpoint and check that it throws `SplitwiseOAuthException`. Splitwise answers an invalid code and invalid
  app credentials alike (an HTML 404 page), so only a full sign-in in a browser shows that the credentials work.

They are not run in CI. Use an account you test with: the round trip creates real data, and Splitwise may send
notifications about it.

## Repository layout

```
src/Splitwise/                                    the client library
src/Splitwise.Extensions.DependencyInjection/     dependency injection integration
tests/Splitwise.Tests/                            unit and contract tests
tests/Splitwise.IntegrationTests/                 tests against the live API (opt-in)
samples/ConsoleNoDi/                              console sample without DI, published with Native AOT
samples/WorkerWithDi/                             generic host sample with DI
openapi/                                          the Splitwise OpenAPI spec the models are built from
eng/                                              maintenance scripts
```

## Updating the Splitwise API spec

The data models are built from the official OpenAPI spec in
[splitwise/api-docs](https://github.com/splitwise/api-docs). To import the latest version:

```sh
dotnet run eng/update-spec.cs                          # latest commit on main
dotnet run eng/update-spec.cs -- --ref <ref>           # a specific branch, tag or commit
dotnet run eng/update-spec.cs -- --summary summary.md  # also write the summary to a Markdown file
```

The wrappers `eng/update-spec.sh` and `eng/update-spec.ps1` do the same and pass their arguments on.

Updating needs [Node.js](https://nodejs.org/) (for `npx`) in addition to the .NET SDK. Building and testing the
library does not.

The script currently:

1. Resolves the ref to an exact commit through the GitHub API.
2. Downloads that commit and replaces `openapi/upstream/` with the spec files (`splitwise.yaml`, `paths/`, `schemas/`,
   `responses/`).
3. Bundles the multi-file spec into `openapi/splitwise.bundled.json` with
   [Redocly CLI](https://redocly.com/docs/cli/) (version pinned in the script). Schemas that upstream only references
   by file become named entries under `components/schemas`.
4. Gives every schema and response exactly one PascalCase name (for example `User`, `Expense`, `ByShares`), so the
   generated C# types get clean names. Names that need a manual choice are listed as overrides in the script
   (`schemas/expense/common.yaml` becomes `ExpenseCommon`).
5. Moves request and response bodies that upstream writes inline into `components/schemas`, named after their
   endpoint: `CreateGroupRequest`, `CreateGroupResponse`, `CreateGroup400Response`.
6. Applies `openapi/patches.json` to fix known errors in the upstream spec (see below) and writes the result to
   `openapi/splitwise.bundled.json`.
7. Generates the internal data classes in `src/Splitwise/Generated/SplitwiseDtos.g.cs` with
   [NSwag](https://github.com/RicoSuter/NSwag) (a local dotnet tool, see `.config/dotnet-tools.json`; settings in
   `openapi/nswag.json`).
8. Writes the imported commit and its date to `openapi/SPEC_VERSION`.
9. Runs `dotnet build -warnaserror` and `dotnet test`.
10. Prints a summary: endpoints (method and path) and schemas added, removed or changed, generated types added or
    removed, and the build and test results.

The script exits with 1 if the build or the tests fail. The files are updated and the summary is printed anyway,
so you can see what broke. Running it twice for the same commit produces no changes. Set `GITHUB_TOKEN` if you hit
the GitHub API rate limit.

The public API cannot change during an update: the generated types are internal, and any change to the public
surface fails the build through the public API analyzer (`PublicAPI.Shipped.txt`, `PublicAPI.Unshipped.txt`).

If Splitwise adds, removes or retags an endpoint, the endpoint coverage tests fail (step 9) and list each difference
between `openapi/splitwise.bundled.json` and the endpoint registry in `src/Splitwise/Internal/Endpoints.cs`. The
registry has one group per documentation tag, and each group matches a property of `ISplitwiseClient`. If a response
changes in a way the client cannot read, the contract tests fail and name the endpoint.

### Weekly update pull request

The workflow `.github/workflows/update-spec.yml` runs the script every Monday at 06:00 UTC, and on demand from the
Actions tab (optionally with an upstream ref). If anything changed, it commits to the branch `update-spec` and opens a
pull request against `develop` with the summary as its description, or updates the open one. A failing build or test
is marked in the pull request title. It never pushes to `develop` or `main` itself.

One-time setup: in the repository settings under Actions → General, enable "Allow GitHub Actions to create and
approve pull requests". Pull requests opened with the built-in token do not trigger other workflows, so `ci.yml` does
not run on them; the update itself builds and tests, and the result is in the description.

### Generated code

`src/Splitwise/Generated/` is generated. Never edit it by hand: the next update overwrites it. Fix the spec with a
patch instead (see below).

The generated classes are `internal` in the namespace `Splitwise.Generated`. They only serve to read and write
the JSON. The public models (not implemented yet) are written by hand and mapped from them, so a spec update never
changes the public API unnoticed.

Enum-like values (for example a group's `type`) are generated as plain `string` properties, not C# enums: a
generated enum would fail to read any value Splitwise adds later. The public models will convert them to enums
with an `Unknown` member. `splitwise.bundled.json` keeps the allowed values.

### Fixing errors in the upstream spec

Errors in the upstream spec (for example IDs declared as 32-bit integers) are fixed in `openapi/patches.json`,
never in generated code. The file is an [RFC 6902 JSON Patch](https://datatracker.ietf.org/doc/html/rfc6902)
supporting `add`, `remove`, `replace` and `test`, applied to the bundled spec after renaming, so paths use the
final names:

```json
{"op": "add", "path": "/components/schemas/User/properties/id/format", "value": "int64"}
```

To add a patch: add the operation to `patches.json`, explain it in `openapi/patches.md`, and run the update script.
When a patch no longer applies because upstream changed, the update fails and names the operation. Fix or remove
it and run the script again. To patch an array element by position, put a `test` operation in front of it (as the
existing query parameter patches do), so a reordering upstream fails instead of patching the wrong element.

The files in `openapi/` belong to Splitwise and are not covered by this project's MIT license (see `NOTICE`).

## Versioning and releases

The version of both packages is set by hand in `Directory.Build.props` (`<Version>`). When a new version reaches
`main`, the release workflow builds, tests and packs, then creates the GitHub release `v<Version>` with the packages
attached. Pushes that keep the same version do not create a release.

## License

MIT, see `LICENSE`. The Splitwise API spec under `openapi/` is excluded, see `NOTICE`.
