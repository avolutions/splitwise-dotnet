using System.Net;

namespace Splitwise;

/// <summary>
/// The Splitwise API rejected a request.
/// </summary>
/// <remarks>
/// Thrown for every unsuccessful HTTP status, and also for HTTP 200 responses whose <c>errors</c> object is not
/// empty or that contain <c>"success": false</c>: Splitwise reports failed writes that way.
/// Subclasses exist for 401, 403, 404 and 429.
/// </remarks>
public class SplitwiseApiException : HttpRequestException
{
    /// <summary>
    /// The maximum length of <see cref="RawResponse"/>, in characters.
    /// </summary>
    public const int MaxRawResponseLength = 4096;

    /// <summary>
    /// Creates an exception for a rejected request.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="statusCode">The HTTP status code of the response.</param>
    /// <param name="errors">All error messages from the response, flattened.</param>
    /// <param name="fieldErrors">Error messages per request field, if the response named fields.</param>
    /// <param name="rawResponse">The response body. Truncated to <see cref="MaxRawResponseLength"/> characters.</param>
    /// <param name="innerException">The exception that caused this one, if any.</param>
    public SplitwiseApiException(
        string message,
        HttpStatusCode statusCode,
        IReadOnlyList<string>? errors = null,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null,
        string? rawResponse = null,
        Exception? innerException = null)
        : base(message, innerException, statusCode)
    {
        StatusCode = statusCode;
        Errors = errors ?? [];
        FieldErrors = fieldErrors ?? new Dictionary<string, string[]>();
        RawResponse = rawResponse is { Length: > MaxRawResponseLength } ? rawResponse[..MaxRawResponseLength] : rawResponse;
    }

    /// <summary>
    /// The HTTP status code of the response. <see cref="HttpStatusCode.OK"/> when Splitwise reported errors in a
    /// successful response.
    /// </summary>
    public new HttpStatusCode StatusCode { get; }

    /// <summary>
    /// All error messages from the response, flattened into readable text. Field errors are included as
    /// <c>"field: message"</c>.
    /// </summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    /// Error messages per request field, for example <c>"cost"</c>. Empty if the response named no fields.
    /// </summary>
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; }

    /// <summary>
    /// The response body, truncated to <see cref="MaxRawResponseLength"/> characters. Null if there was no body.
    /// </summary>
    public string? RawResponse { get; }
}
