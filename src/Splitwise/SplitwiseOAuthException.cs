using System.Net;

namespace Splitwise;

/// <summary>
/// The Splitwise OAuth token endpoint rejected a request, for example because the authorization code expired.
/// </summary>
/// <remarks>
/// <see cref="SplitwiseApiException.RawResponse"/> is always null here, so no part of an OAuth exchange ends up in
/// logs by accident.
/// </remarks>
public sealed class SplitwiseOAuthException : SplitwiseApiException
{
    /// <summary>
    /// Creates an exception for a rejected OAuth request.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="statusCode">The HTTP status code of the response.</param>
    /// <param name="error">The OAuth error code, for example <c>invalid_grant</c>, if the response had one.</param>
    /// <param name="errorDescription">The OAuth error description, if the response had one.</param>
    /// <param name="innerException">The exception that caused this one, if any.</param>
    public SplitwiseOAuthException(
        string message,
        HttpStatusCode statusCode,
        string? error = null,
        string? errorDescription = null,
        Exception? innerException = null)
        : base(message, statusCode, errorDescription is null ? [] : [errorDescription], innerException: innerException)
    {
        Error = error;
        ErrorDescription = errorDescription;
    }

    /// <summary>The OAuth error code, for example <c>invalid_grant</c> or <c>invalid_client</c>.</summary>
    public string? Error { get; }

    /// <summary>The OAuth error description, if the response had one.</summary>
    public string? ErrorDescription { get; }
}
