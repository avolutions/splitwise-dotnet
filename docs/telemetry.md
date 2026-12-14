# Tracing and metrics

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
