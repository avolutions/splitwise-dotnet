namespace Splitwise;

/// <summary>
/// An OAuth access token from <see cref="SplitwiseOAuth.ExchangeCodeAsync"/>.
/// </summary>
/// <remarks>
/// <see cref="ToString"/> does not include the token, so logging this object does not leak it. Store the token as
/// securely as a password.
/// </remarks>
public sealed record SplitwiseAccessToken
{
    /// <summary>The access token. Pass it to <see cref="StaticTokenProvider"/> or your own token provider.</summary>
    public required string AccessToken { get; init; }

    /// <summary>The token type, normally <c>bearer</c>.</summary>
    public required string TokenType { get; init; }

    /// <summary>How long the token is valid, if Splitwise said so.</summary>
    public TimeSpan? ExpiresIn { get; init; }

    /// <summary>A token to get a new access token, if Splitwise returned one.</summary>
    public string? RefreshToken { get; init; }

    /// <summary>Describes the token without revealing it.</summary>
    public override string ToString() =>
        $"SplitwiseAccessToken {{ TokenType = {TokenType}, ExpiresIn = {ExpiresIn?.ToString() ?? "unknown"}, HasRefreshToken = {RefreshToken is not null} }}";
}
