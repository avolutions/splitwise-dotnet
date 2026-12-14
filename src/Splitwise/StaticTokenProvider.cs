namespace Splitwise;

/// <summary>
/// An <see cref="ISplitwiseTokenProvider"/> that always returns the same access token.
/// </summary>
public sealed class StaticTokenProvider : ISplitwiseTokenProvider
{
    private readonly string _accessToken;

    /// <summary>
    /// Creates a provider for a fixed access token, for example one returned by the OAuth 2 token exchange.
    /// </summary>
    /// <param name="accessToken">The access token.</param>
    /// <exception cref="ArgumentException"><paramref name="accessToken"/> is null, empty or white space.</exception>
    public StaticTokenProvider(string accessToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);
        _accessToken = accessToken;
    }

    /// <inheritdoc />
    public ValueTask<string> GetAccessTokenAsync(CancellationToken cancellationToken) => ValueTask.FromResult(_accessToken);
}
