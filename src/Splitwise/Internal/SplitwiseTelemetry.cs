using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Reflection;

namespace Splitwise.Internal;

/// <summary>
/// Tracing and metrics for API calls, under the name <see cref="Name"/>.
/// </summary>
/// <remarks>
/// One activity and one duration measurement per API call, covering all its retries; the HTTP requests of each
/// attempt appear as child activities from <c>System.Net.Http</c>. Only the method, the endpoint path as the spec
/// writes it (<c>/get_expense/{id}</c>, never an actual ID or query), the status code, the retry count and the error
/// type are recorded: never keys, tokens, bodies or error messages, which can contain personal data.
/// </remarks>
internal static class SplitwiseTelemetry
{
    /// <summary>The name of the <see cref="ActivitySource"/> and the <see cref="Meter"/>.</summary>
    public const string Name = "Splitwise";

    /// <summary>The library version without the commit suffix, for example <c>0.1.0</c>.</summary>
    public static readonly string Version = ReadVersion();

    public static readonly ActivitySource Source = new(Name, Version);

    private static readonly Meter Meter = new(Name, Version);

    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>(
        "splitwise.client.operation.duration",
        unit: "s",
        description: "Duration of Splitwise API calls, including retries and waits between them.",
        tags: null,
        advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = [0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 30, 60, 120] });

    private static readonly Counter<long> Retries = Meter.CreateCounter<long>(
        "splitwise.client.retries",
        unit: "{retry}",
        description: "Retries of Splitwise API calls after HTTP 429, HTTP 503 or a network error.");

    /// <summary>Marks a request with the endpoint it was created from, so the path template can be recorded.</summary>
    internal static readonly HttpRequestOptionsKey<Endpoint> EndpointKey = new("Splitwise.Endpoint");

    /// <summary>Starts recording an API call. Dispose the result when the call has finished.</summary>
    public static Operation Start(HttpRequestMessage request, TimeProvider timeProvider) =>
        new(request.Method.Method, request.Options.TryGetValue(EndpointKey, out var endpoint) ? endpoint.Path : "unknown", timeProvider);

    /// <summary>One API call being recorded.</summary>
    internal sealed class Operation : IDisposable
    {
        private readonly TimeProvider _timeProvider;
        private readonly long _started;
        private readonly TagList _tags;
        private readonly Activity? _activity;
        private int _retries;
        private int? _statusCode;
        private string? _errorType;

        public Operation(string method, string urlTemplate, TimeProvider timeProvider)
        {
            _timeProvider = timeProvider;
            _started = timeProvider.GetTimestamp();
            _tags = new TagList { { "http.request.method", method }, { "url.template", urlTemplate } };
            _activity = Source.StartActivity($"{method} {urlTemplate}", ActivityKind.Client);
            if (_activity is { IsAllDataRequested: true })
            {
                _activity.SetTag("http.request.method", method);
                _activity.SetTag("url.template", urlTemplate);
            }
        }

        /// <summary>Records that the call will be tried again.</summary>
        /// <param name="reason">The status code that caused it, or null for a network error.</param>
        /// <param name="delay">The wait before the next attempt.</param>
        public void Retrying(HttpStatusCode? reason, TimeSpan delay)
        {
            _retries++;
            var reasonText = reason is { } status ? ((int)status).ToString(System.Globalization.CultureInfo.InvariantCulture) : "network_error";
            var tags = _tags;
            tags.Add("splitwise.retry.reason", reasonText);
            Retries.Add(1, tags);
            _activity?.AddEvent(new ActivityEvent("splitwise.retry", tags: new ActivityTagsCollection
            {
                { "splitwise.retry.attempt", _retries },
                { "splitwise.retry.reason", reasonText },
                { "splitwise.retry.delay", delay.TotalSeconds },
            }));
        }

        /// <summary>Records the status code of the final response.</summary>
        public void Succeeded(HttpStatusCode statusCode) => _statusCode = (int)statusCode;

        /// <summary>Records that the call failed with <paramref name="exception"/>. Only its type is recorded.</summary>
        public void Failed(Exception exception)
        {
            _errorType = exception.GetType().FullName;
            _statusCode = exception switch
            {
                SplitwiseApiException api => (int)api.StatusCode,
                HttpRequestException { StatusCode: { } status } => (int)status,
                _ => _statusCode,
            };
        }

        public void Dispose()
        {
            var tags = _tags;
            if (_statusCode is { } status)
            {
                tags.Add("http.response.status_code", status);
            }
            if (_errorType is not null)
            {
                tags.Add("error.type", _errorType);
            }
            Duration.Record(_timeProvider.GetElapsedTime(_started).TotalSeconds, tags);

            if (_activity is not null)
            {
                if (_statusCode is { } code)
                {
                    _activity.SetTag("http.response.status_code", code);
                }
                _activity.SetTag("splitwise.retry_count", _retries);
                if (_errorType is not null)
                {
                    _activity.SetTag("error.type", _errorType);
                    _activity.SetStatus(ActivityStatusCode.Error, _errorType);
                }
                _activity.Dispose();
            }
        }
    }

    private static string ReadVersion()
    {
        var version = typeof(SplitwiseTelemetry).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var plus = version.IndexOf('+', StringComparison.Ordinal); // drop the "+<commit>" suffix added by SourceLink
        return plus >= 0 ? version[..plus] : version;
    }
}
