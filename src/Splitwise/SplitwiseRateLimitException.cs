using System.Net;

namespace Splitwise;

/// <summary>
/// HTTP 429: too many requests. Thrown after the client's retries (<see cref="SplitwiseClientOptions.MaxRetries"/>)
/// are used up.
/// </summary>
public sealed class SplitwiseRateLimitException : SplitwiseApiException
{
    /// <summary>
    /// Creates an exception for an HTTP 429 response.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="retryAfter">How long to wait before the next request, from the <c>Retry-After</c> header.</param>
    /// <param name="errors">All error messages from the response, flattened.</param>
    /// <param name="rawResponse">The response body. Truncated to <see cref="SplitwiseApiException.MaxRawResponseLength"/> characters.</param>
    public SplitwiseRateLimitException(string message, TimeSpan? retryAfter = null, IReadOnlyList<string>? errors = null, string? rawResponse = null)
        : base(message, HttpStatusCode.TooManyRequests, errors, rawResponse: rawResponse)
    {
        RetryAfter = retryAfter;
    }

    /// <summary>
    /// How long to wait before the next request, from the <c>Retry-After</c> header. Null if the response had none.
    /// </summary>
    public TimeSpan? RetryAfter { get; }
}
