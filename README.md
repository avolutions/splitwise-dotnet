# Splitwise .NET client

An **unofficial** .NET client library for the [Splitwise API v3.0](https://dev.splitwise.com/).

This project is not affiliated with, endorsed by, or supported by Splitwise, Inc. Using the Splitwise API
means accepting the [Splitwise API Terms of Use](https://dev.splitwise.com/#section/Terms-of-Use).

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

## Quick start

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

With dependency injection:

```csharp
builder.Services.AddSplitwiseClient(builder.Configuration.GetSection("Splitwise"));

// then inject ISplitwiseClient
```

## Documentation

- [Using the client](https://github.com/avolutions/splitwise-dotnet/blob/main/docs/usage.md): creating a client and
  every call, with examples
- [Configuration and errors](https://github.com/avolutions/splitwise-dotnet/blob/main/docs/configuration.md): options,
  exceptions and retries
- [Dependency injection](https://github.com/avolutions/splitwise-dotnet/blob/main/docs/dependency-injection.md)
- [OAuth](https://github.com/avolutions/splitwise-dotnet/blob/main/docs/oauth.md)
- [Tracing and metrics](https://github.com/avolutions/splitwise-dotnet/blob/main/docs/telemetry.md)
- Samples: [console app with Native AOT](https://github.com/avolutions/splitwise-dotnet/tree/main/samples/ConsoleNoDi)
  and [worker with dependency injection](https://github.com/avolutions/splitwise-dotnet/tree/main/samples/WorkerWithDi)
- [Changelog](https://github.com/avolutions/splitwise-dotnet/blob/main/CHANGELOG.md)
- [Contributing](https://github.com/avolutions/splitwise-dotnet/blob/main/CONTRIBUTING.md): building, testing,
  updating the API spec and releasing

## License

MIT, see [LICENSE](https://github.com/avolutions/splitwise-dotnet/blob/main/LICENSE). The Splitwise API spec under
`openapi/` is excluded, see [NOTICE](https://github.com/avolutions/splitwise-dotnet/blob/main/NOTICE).
