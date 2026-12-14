# Configuration and errors

## Configuration

`SplitwiseClientOptions` holds the settings for a client:

| Option | Default | Meaning |
|---|---|---|
| `ApiKey` | none | A personal API key. |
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

Specific statuses have their own subclass: `SplitwiseAuthenticationException` (401), `SplitwiseForbiddenException`
(403), `SplitwiseNotFoundException` (404) and `SplitwiseRateLimitException` (429, with `RetryAfter`). For an expense
that does not exist, Splitwise answers 403, so `GetAsync` throws `SplitwiseForbiddenException` there.

## Retries

GET requests are retried up to `MaxRetries` times (default 2) after HTTP 429, HTTP 503 or a network error. The
client waits as long as the `Retry-After` header asks (seconds or a date); without the header it waits about 1 second,
then 2, then 4, with a little randomness. Write requests (POST) are never retried, so nothing is created twice.

If the server asks for a longer wait than `Timeout`, the client does not wait: it throws
`SplitwiseRateLimitException` right away, with `RetryAfter` set, so you can decide what to do. Timeouts are not
retried. Every attempt has its own timeout, and canceling your `CancellationToken` also stops a running wait.
After the last retry, the last error is thrown.
