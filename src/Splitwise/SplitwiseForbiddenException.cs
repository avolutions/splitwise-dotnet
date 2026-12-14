using System.Net;

namespace Splitwise;

/// <summary>
/// HTTP 403: the authenticated user may not access the resource, for example a group they are not a member of.
/// </summary>
public sealed class SplitwiseForbiddenException : SplitwiseApiException
{
    /// <summary>
    /// Creates an exception for an HTTP 403 response.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="errors">All error messages from the response, flattened.</param>
    /// <param name="rawResponse">The response body. Truncated to <see cref="SplitwiseApiException.MaxRawResponseLength"/> characters.</param>
    public SplitwiseForbiddenException(string message, IReadOnlyList<string>? errors = null, string? rawResponse = null)
        : base(message, HttpStatusCode.Forbidden, errors, rawResponse: rawResponse)
    {
    }
}
