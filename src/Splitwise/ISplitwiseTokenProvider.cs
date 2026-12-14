namespace Splitwise;

/// <summary>
/// Supplies the OAuth 2 access token for requests to the Splitwise API.
/// </summary>
/// <remarks>
/// The client calls <see cref="GetAccessTokenAsync"/> once per request, so an implementation can refresh or rotate
/// tokens. Use <see cref="StaticTokenProvider"/> for a token that does not change.
/// </remarks>
public interface ISplitwiseTokenProvider
{
    /// <summary>
    /// Returns the access token to send as <c>Authorization: Bearer &lt;token&gt;</c>.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The access token.</returns>
    ValueTask<string> GetAccessTokenAsync(CancellationToken cancellationToken);
}
