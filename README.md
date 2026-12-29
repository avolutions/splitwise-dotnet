# Splitwise .NET client

[![Build and tests](https://github.com/avolutions/splitwise-dotnet/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/avolutions/splitwise-dotnet/actions/workflows/ci.yml)
[![Release](https://github.com/avolutions/splitwise-dotnet/actions/workflows/publish.yml/badge.svg)](https://github.com/avolutions/splitwise-dotnet/actions/workflows/publish.yml)
[![NuGet](https://img.shields.io/nuget/v/Avolutions.Splitwise)](https://www.nuget.org/packages/Avolutions.Splitwise)
[![NuGet downloads](https://img.shields.io/nuget/dt/Avolutions.Splitwise)](https://www.nuget.org/packages/Avolutions.Splitwise)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/github/license/avolutions/splitwise-dotnet)](https://github.com/avolutions/splitwise-dotnet/blob/main/LICENSE)

A .NET client library for the [Splitwise API v3.0](https://dev.splitwise.com/).

The client is built from Splitwise's official [OpenAPI specification](https://github.com/splitwise/api-docs): the
types that read and write the JSON are generated from it, and tests check every endpoint against it. A weekly workflow
imports new versions of the specification, so changes to the API show up as a pull request.

## Features

- All 27 endpoints: users, groups, friends, expenses, comments, notifications, currencies and categories
- Immutable models, `long` IDs, `decimal` amounts, and enums that never break on new values
- Paging over all expenses with `IAsyncEnumerable`
- Retries of reading requests after rate limits and transient errors, honoring `Retry-After`
- Typed exceptions with Splitwise's error messages, also for failures Splitwise reports with HTTP 200
- API keys and OAuth 2, including a helper for the authorization code flow
- Dependency injection with `IHttpClientFactory` and configuration binding
- Tracing and metrics through `ActivitySource` and `Meter`
- No runtime dependencies, trimming and Native AOT compatible

## Installation

```sh
dotnet add package Avolutions.Splitwise

# Optional: dependency injection and IHttpClientFactory
dotnet add package Avolutions.Splitwise.Extensions.DependencyInjection
```

Both packages target .NET 10.

# Quick Start

## With API key

A personal API key acts on your own account.

```csharp
using Splitwise;
using Splitwise.Models;

using var client = new SplitwiseClient("your-api-key");

CurrentUser me = await client.Users.GetCurrentAsync();
Console.WriteLine($"Signed in as {me.FirstName}");

foreach (Friend friend in await client.Friends.ListAsync())
{
    // Positive amounts: the friend owes you.
    Console.WriteLine($"{friend.FirstName}: {string.Join(", ", friend.Balance.Select(b => $"{b.Amount} {b.CurrencyCode}"))}");
}

Expense brunch = await client.Expenses.CreateAsync(
    ExpenseRequest.SplitEqually(groupId: 391, cost: 25m, description: "Brunch") with { CurrencyCode = "EUR" });
```

With dependency injection (package `Avolutions.Splitwise.Extensions.DependencyInjection`), register the client once
and inject `ISplitwiseClient` wherever you need it:

```csharp
// Program.cs
builder.Services.AddSplitwiseClient(builder.Configuration.GetSection("Splitwise"));
builder.Services.AddScoped<BalanceService>();

// BalanceService.cs
public sealed class BalanceService(ISplitwiseClient splitwise)
{
    public async Task<decimal> GetOpenBalanceAsync(string currency, CancellationToken cancellationToken)
    {
        var friends = await splitwise.Friends.ListAsync(cancellationToken);
        return friends.SelectMany(f => f.Balance).Where(b => b.CurrencyCode == currency).Sum(b => b.Amount);
    }
}
```

The settings come from configuration, so the key stays out of your code. Set it as the environment variable
`Splitwise__ApiKey` or with `dotnet user-secrets set Splitwise:ApiKey <key>`, and other options in `appsettings.json`:

```json
{
  "Splitwise": {
    "Timeout": "00:00:30",
    "MaxRetries": 2
  }
}
```

A missing key stops the application at startup, not at the first call. See
[Dependency injection](https://github.com/avolutions/splitwise-dotnet/blob/main/docs/dependency-injection.md) for all
options.

## With OAuth

OAuth 2 lets your app act for other Splitwise users. You need your app's client ID, client secret and redirect URI.

```csharp
using Splitwise;
using Splitwise.Models;

using var oauth = new SplitwiseOAuth(clientId, clientSecret);
var redirectUri = new Uri("https://app.example.com/callback");

// 1. Send the user to Splitwise. Keep the state, for example in the session.
string state = SplitwiseOAuth.CreateState();
Uri loginUrl = oauth.GetAuthorizationUrl(redirectUri, state);

// 2. Splitwise redirects to https://app.example.com/callback?code=...&state=...
//    Reject the request unless state matches the value you kept.

// 3. Exchange the code for an access token, store it securely, and use it.
SplitwiseAccessToken token = await oauth.ExchangeCodeAsync(code, redirectUri);

using var client = new SplitwiseClient(new SplitwiseClientOptions
{
    TokenProvider = new StaticTokenProvider(token.AccessToken),
});
CurrentUser user = await client.Users.GetCurrentAsync();
```

To load tokens per user or from a store, implement `ISplitwiseTokenProvider`. See [OAuth](https://github.com/avolutions/splitwise-dotnet/blob/main/docs/oauth.md)
for details.

# API overview

The client groups the endpoints like the [API documentation](https://dev.splitwise.com/):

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

# Documentation

- [Using the client](https://github.com/avolutions/splitwise-dotnet/blob/main/docs/usage.md): creating a client and
  every call, with examples
- [Configuration and errors](https://github.com/avolutions/splitwise-dotnet/blob/main/docs/configuration.md): options,
  exceptions and retries
- [Dependency injection](https://github.com/avolutions/splitwise-dotnet/blob/main/docs/dependency-injection.md)
- [OAuth](https://github.com/avolutions/splitwise-dotnet/blob/main/docs/oauth.md)
- [Tracing and metrics](https://github.com/avolutions/splitwise-dotnet/blob/main/docs/telemetry.md)
- Samples: [console app with Native AOT](https://github.com/avolutions/splitwise-dotnet/tree/main/samples/ConsoleNoDi)
  and [worker with dependency injection](https://github.com/avolutions/splitwise-dotnet/tree/main/samples/WorkerWithDi)
- [Releases](https://github.com/avolutions/splitwise-dotnet/releases): what changed in each version
- [Contributing](https://github.com/avolutions/splitwise-dotnet/blob/main/CONTRIBUTING.md): building, testing,
  updating the API spec and releasing

# License

MIT, see [LICENSE](https://github.com/avolutions/splitwise-dotnet/blob/main/LICENSE). The Splitwise API specification
under `openapi/` is excluded, see [NOTICE](https://github.com/avolutions/splitwise-dotnet/blob/main/NOTICE).

# Disclaimer

This project is not affiliated with, endorsed by, or supported by Splitwise, Inc. Using the Splitwise API means
accepting the [Splitwise API Terms of Use](https://dev.splitwise.com/#section/Terms-of-Use).
