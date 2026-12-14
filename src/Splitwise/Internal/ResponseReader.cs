using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Splitwise.Internal;

/// <summary>
/// Turns an HTTP response into a result or a <see cref="SplitwiseApiException"/>.
/// </summary>
internal static class ResponseReader
{
    /// <summary>
    /// Reads a successful response body as <typeparamref name="T"/>.
    /// </summary>
    /// <exception cref="SplitwiseApiException">
    /// The status is not successful; the body reports errors or <c>"success": false</c> (status 200); or the body is
    /// empty, not JSON, or does not match <typeparamref name="T"/>.
    /// </exception>
    public static async Task<T> ReadAsync<T>(HttpResponseMessage response, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken, TimeProvider? timeProvider = null)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var status = response.StatusCode;

        if (!response.IsSuccessStatusCode)
        {
            throw CreateException(status, ErrorParser.Parse(body), body, RetryAfter(response, timeProvider));
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            throw new SplitwiseApiException($"Splitwise returned HTTP {(int)status} with an empty body.", status, rawResponse: body);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException exception)
        {
            throw new SplitwiseApiException($"Splitwise returned HTTP {(int)status} with a body that is not valid JSON.", status, rawResponse: body, innerException: exception);
        }

        using (document)
        {
            var errors = ErrorParser.Parse(document.RootElement);
            if (errors.HasErrors)
            {
                throw CreateException(status, errors, body, retryAfter: null);
            }

            try
            {
                return document.Deserialize(typeInfo)
                    ?? throw new SplitwiseApiException($"Splitwise returned HTTP {(int)status} with a null body.", status, rawResponse: body);
            }
            catch (JsonException exception)
            {
                throw new SplitwiseApiException(
                    $"The Splitwise response could not be read as {typeof(T).Name}: {exception.Message}",
                    status,
                    rawResponse: body,
                    innerException: exception);
            }
        }
    }

    private static SplitwiseApiException CreateException(HttpStatusCode status, ErrorParser errors, string? body, TimeSpan? retryAfter)
    {
        var message = errors.Errors.Count > 0
            ? $"Splitwise API request failed (HTTP {(int)status}): {string.Join(" ", errors.Errors)}"
            : status == HttpStatusCode.OK
                ? "Splitwise reported that the request did not succeed (HTTP 200, \"success\": false)."
                : $"Splitwise API request failed (HTTP {(int)status} {status}).";

        return status switch
        {
            HttpStatusCode.Unauthorized => new SplitwiseAuthenticationException(message, errors.Errors, body),
            HttpStatusCode.Forbidden => new SplitwiseForbiddenException(message, errors.Errors, body),
            HttpStatusCode.NotFound => new SplitwiseNotFoundException(message, errors.Errors, body),
            HttpStatusCode.TooManyRequests => new SplitwiseRateLimitException(message, retryAfter, errors.Errors, body),
            _ => new SplitwiseApiException(message, status, errors.Errors, errors.FieldErrors, body),
        };
    }

    /// <summary>The <c>Retry-After</c> header as a delay: seconds as given, or the time until the given date.</summary>
    internal static TimeSpan? RetryAfter(HttpResponseMessage response, TimeProvider? timeProvider = null) =>
        response.Headers.RetryAfter switch
        {
            { Delta: { } delta } => delta,
            { Date: { } date } => date - (timeProvider ?? TimeProvider.System).GetUtcNow() is var wait && wait > TimeSpan.Zero ? wait : TimeSpan.Zero,
            _ => null,
        };
}
