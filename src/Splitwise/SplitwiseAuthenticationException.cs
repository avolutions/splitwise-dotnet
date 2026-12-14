using System.Net;

namespace Splitwise;

/// <summary>
/// HTTP 401: the API key or access token is missing, invalid or revoked.
/// </summary>
public sealed class SplitwiseAuthenticationException : SplitwiseApiException
{
    /// <summary>
    /// Creates an exception for an HTTP 401 response.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="errors">All error messages from the response, flattened.</param>
    /// <param name="rawResponse">The response body. Truncated to <see cref="SplitwiseApiException.MaxRawResponseLength"/> characters.</param>
    public SplitwiseAuthenticationException(string message, IReadOnlyList<string>? errors = null, string? rawResponse = null)
        : base(message, HttpStatusCode.Unauthorized, errors, rawResponse: rawResponse)
    {
    }
}
