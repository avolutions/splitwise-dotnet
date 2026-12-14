using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Splitwise;

/// <summary>
/// The OAuth 2 authorization code flow for apps that act for other Splitwise users.
/// </summary>
/// <remarks>
/// <list type="number">
/// <item>Send the user to <see cref="GetAuthorizationUrl"/>, with a fresh <see cref="CreateState"/> value that you keep.</item>
/// <item>Splitwise redirects back to your redirect URI with <c>code</c> and <c>state</c>. Check that <c>state</c> matches.</item>
/// <item>Exchange the code with <see cref="ExchangeCodeAsync"/> and use the access token with the client.</item>
/// </list>
/// Register your app and its redirect URI at <c>https://secure.splitwise.com/apps</c> to get a client ID and secret.
/// The client secret and tokens are never put into exception messages.
/// </remarks>
public sealed class SplitwiseOAuth : IDisposable
{
    /// <summary>Splitwise's authorization endpoint.</summary>
    public static Uri DefaultAuthorizationEndpoint { get; } = new("https://secure.splitwise.com/oauth/authorize");

    /// <summary>Splitwise's token endpoint.</summary>
    public static Uri DefaultTokenEndpoint { get; } = new("https://secure.splitwise.com/oauth/token");

    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly HttpMessageInvoker _invoker;
    private readonly bool _disposeInvoker;

    /// <summary>
    /// Creates the helper with its own connection, which it releases in <see cref="Dispose"/>.
    /// </summary>
    /// <param name="clientId">The app's client ID (called "consumer key" on Splitwise's app page).</param>
    /// <param name="clientSecret">The app's client secret.</param>
    /// <exception cref="ArgumentException"><paramref name="clientId"/> or <paramref name="clientSecret"/> is empty.</exception>
    public SplitwiseOAuth(string clientId, string clientSecret)
        : this(clientId, clientSecret, new HttpClient(), disposeInvoker: true)
    {
    }

    /// <summary>
    /// Creates the helper with an <see cref="HttpClient"/> you own and dispose yourself.
    /// </summary>
    /// <param name="clientId">The app's client ID.</param>
    /// <param name="clientSecret">The app's client secret.</param>
    /// <param name="httpClient">The HTTP client for the token request.</param>
    /// <exception cref="ArgumentNullException"><paramref name="httpClient"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="clientId"/> or <paramref name="clientSecret"/> is empty.</exception>
    public SplitwiseOAuth(string clientId, string clientSecret, HttpClient httpClient)
        : this(clientId, clientSecret, httpClient ?? throw new ArgumentNullException(nameof(httpClient)), disposeInvoker: false)
    {
    }

    internal SplitwiseOAuth(string clientId, string clientSecret, HttpMessageInvoker invoker, bool disposeInvoker)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientSecret);
        _clientId = clientId;
        _clientSecret = clientSecret;
        _invoker = invoker;
        _disposeInvoker = disposeInvoker;
    }

    /// <summary>The authorization endpoint. Change it only for tests against another server.</summary>
    public Uri AuthorizationEndpoint { get; init; } = DefaultAuthorizationEndpoint;

    /// <summary>The token endpoint. Change it only for tests against another server.</summary>
    public Uri TokenEndpoint { get; init; } = DefaultTokenEndpoint;

    /// <summary>
    /// Creates a random value for the <c>state</c> parameter, which protects the redirect against forgery.
    /// </summary>
    /// <returns>32 random bytes as URL-safe Base64 text.</returns>
    public static string CreateState() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>
    /// Builds the URL to send the user to, where they allow your app to access their Splitwise account.
    /// </summary>
    /// <param name="redirectUri">Where Splitwise sends the user back to. Must match the URI registered for the app.</param>
    /// <param name="state">A value from <see cref="CreateState"/>; check that the redirect returns the same value.</param>
    /// <returns>The authorization URL with <c>response_type=code</c>, the client ID, the redirect URI and the state.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="redirectUri"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="redirectUri"/> is not absolute, or <paramref name="state"/> is empty.</exception>
    public Uri GetAuthorizationUrl(Uri redirectUri, string state)
    {
        CheckRedirectUri(redirectUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(state);

        var query = string.Join('&',
            Pair("response_type", "code"),
            Pair("client_id", _clientId),
            Pair("redirect_uri", redirectUri.AbsoluteUri),
            Pair("state", state));
        return new UriBuilder(AuthorizationEndpoint) { Query = query }.Uri;
    }

    /// <summary>
    /// Exchanges the <c>code</c> from the redirect for an access token.
    /// </summary>
    /// <param name="code">The <c>code</c> query parameter of the redirect.</param>
    /// <param name="redirectUri">The same redirect URI as in <see cref="GetAuthorizationUrl"/>.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The access token.</returns>
    /// <remarks>
    /// The client ID and secret are sent with HTTP Basic authentication, the method every OAuth 2 server must support.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="redirectUri"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="code"/> is empty, or <paramref name="redirectUri"/> is not absolute.</exception>
    /// <exception cref="SplitwiseOAuthException">Splitwise rejected the code or the app credentials.</exception>
    /// <exception cref="HttpRequestException">The request failed on the network.</exception>
    public async Task<SplitwiseAccessToken> ExchangeCodeAsync(string code, Uri redirectUri, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        CheckRedirectUri(redirectUri);

        using var request = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(
            [
                new("grant_type", "authorization_code"),
                new("code", code),
                new("redirect_uri", redirectUri.AbsoluteUri),
            ]),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Uri.EscapeDataString(_clientId)}:{Uri.EscapeDataString(_clientSecret)}")));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await _invoker.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return ReadToken(response.StatusCode, response.IsSuccessStatusCode, body);
    }

    /// <summary>Releases the connection if the helper created it. An <see cref="HttpClient"/> you passed in is not disposed.</summary>
    public void Dispose()
    {
        if (_disposeInvoker)
        {
            _invoker.Dispose();
        }
    }

    private static SplitwiseAccessToken ReadToken(HttpStatusCode status, bool success, string body)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException exception)
        {
            throw new SplitwiseOAuthException($"The Splitwise token endpoint returned HTTP {(int)status} with a body that is not JSON.", status, innerException: exception);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new SplitwiseOAuthException($"The Splitwise token endpoint returned HTTP {(int)status} with an unexpected body.", status);
            }

            var error = String(root, "error");
            if (!success || error is not null)
            {
                var description = String(root, "error_description");
                var message = $"The Splitwise token request failed (HTTP {(int)status})"
                    + (error is null ? "." : $": {error}")
                    + (description is null ? "" : $" ({description})");
                throw new SplitwiseOAuthException(message, status, error, description);
            }

            var accessToken = String(root, "access_token")
                ?? throw new SplitwiseOAuthException("The Splitwise token response contains no access_token.", status);
            return new SplitwiseAccessToken
            {
                AccessToken = accessToken,
                TokenType = String(root, "token_type") ?? "bearer",
                ExpiresIn = root.TryGetProperty("expires_in", out var expires) && expires.TryGetInt64(out var seconds)
                    ? TimeSpan.FromSeconds(seconds)
                    : null,
                RefreshToken = String(root, "refresh_token"),
            };
        }
    }

    private static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string Pair(string name, string value) => $"{Uri.EscapeDataString(name)}={Uri.EscapeDataString(value)}";

    private static void CheckRedirectUri(Uri redirectUri)
    {
        ArgumentNullException.ThrowIfNull(redirectUri);
        if (!redirectUri.IsAbsoluteUri)
        {
            throw new ArgumentException("The redirect URI must be absolute.", nameof(redirectUri));
        }
    }
}
