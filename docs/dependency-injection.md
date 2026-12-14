# Dependency injection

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

The [WorkerWithDi sample](../samples/WorkerWithDi) shows a complete host: run it with `Splitwise__ApiKey` set.
