using System.Net;

namespace Splitwise;

/// <summary>
/// HTTP 404: the resource does not exist, or it is not visible to the authenticated user.
/// </summary>
public sealed class SplitwiseNotFoundException : SplitwiseApiException
{
    /// <summary>
    /// Creates an exception for an HTTP 404 response.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="errors">All error messages from the response, flattened.</param>
    /// <param name="rawResponse">The response body. Truncated to <see cref="SplitwiseApiException.MaxRawResponseLength"/> characters.</param>
    public SplitwiseNotFoundException(string message, IReadOnlyList<string>? errors = null, string? rawResponse = null)
        : base(message, HttpStatusCode.NotFound, errors, rawResponse: rawResponse)
    {
    }
}
