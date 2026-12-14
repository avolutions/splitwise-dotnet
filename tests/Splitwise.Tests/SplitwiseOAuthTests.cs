using System.Net;
using System.Text;
using System.Web;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class SplitwiseOAuthTests : IDisposable
{
    private const string ClientId = "my-client";
    private const string ClientSecret = "very-secret";
    private static readonly Uri RedirectUri = new("https://app.example.com/callback?from=splitwise");

    private readonly FakeHttpMessageHandler _handler = new();
    private readonly SplitwiseOAuth _oauth;

    public SplitwiseOAuthTests() =>
        _oauth = new SplitwiseOAuth(ClientId, ClientSecret, new HttpMessageInvoker(_handler, disposeHandler: false), disposeInvoker: true);

    public void Dispose()
    {
        _oauth.Dispose();
        _handler.Dispose();
    }

    [TestMethod]
    public void GetAuthorizationUrl_ContainsEveryParameter()
    {
        var url = _oauth.GetAuthorizationUrl(RedirectUri, "state with spaces&more");

        Assert.AreEqual("https://secure.splitwise.com/oauth/authorize", url.GetLeftPart(UriPartial.Path));
        var query = HttpUtility.ParseQueryString(url.Query);
        Assert.AreEqual("code", query["response_type"]);
        Assert.AreEqual(ClientId, query["client_id"]);
        Assert.AreEqual(RedirectUri.AbsoluteUri, query["redirect_uri"]);
        Assert.AreEqual("state with spaces&more", query["state"]);
        Assert.HasCount(4, query);
        Assert.IsFalse(url.AbsoluteUri.Contains(ClientSecret, StringComparison.Ordinal), "The secret never goes into the URL.");
    }

    [TestMethod]
    public void GetAuthorizationUrl_UsesACustomEndpoint()
    {
        using var oauth = new SplitwiseOAuth(ClientId, ClientSecret) { AuthorizationEndpoint = new Uri("https://localhost:5001/authorize") };

        var url = oauth.GetAuthorizationUrl(RedirectUri, "s");

        Assert.AreEqual("https://localhost:5001/authorize", url.GetLeftPart(UriPartial.Path));
    }

    [TestMethod]
    public void GetAuthorizationUrl_ValidatesArguments()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => _oauth.GetAuthorizationUrl(null!, "s"));
        Assert.ThrowsExactly<ArgumentException>(() => _oauth.GetAuthorizationUrl(new Uri("/callback", UriKind.Relative), "s"));
        Assert.ThrowsExactly<ArgumentException>(() => _oauth.GetAuthorizationUrl(RedirectUri, " "));
    }

    [TestMethod]
    public void CreateState_IsRandomAndUrlSafe()
    {
        var states = Enumerable.Range(0, 100).Select(_ => SplitwiseOAuth.CreateState()).ToList();

        Assert.HasCount(100, states.Distinct());
        Assert.IsTrue(states.All(s => s.Length == 43), "32 bytes as unpadded Base64.");
        Assert.IsTrue(states.All(s => s.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')));
    }

    [TestMethod]
    public void Constructor_ValidatesArguments()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new SplitwiseOAuth("", ClientSecret));
        Assert.ThrowsExactly<ArgumentException>(() => new SplitwiseOAuth(ClientId, " "));
        Assert.ThrowsExactly<ArgumentNullException>(() => new SplitwiseOAuth(ClientId, ClientSecret, (HttpClient)null!));
    }

    [TestMethod]
    public async Task ExchangeCodeAsync_PostsTheCodeWithBasicAuthentication()
    {
        _handler.RespondJson("""{"access_token":"the-token","token_type":"bearer"}""");

        var token = await _oauth.ExchangeCodeAsync("the-code", RedirectUri);

        var request = Assert.ContainsSingle(_handler.Requests);
        Assert.AreEqual(HttpMethod.Post, request.Method);
        Assert.AreEqual("https://secure.splitwise.com/oauth/token", request.Uri.AbsoluteUri);
        Assert.AreEqual("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{ClientId}:{ClientSecret}")), request.Header("Authorization"));
        StringAssert.StartsWith(request.Header("Content-Type"), "application/x-www-form-urlencoded");
        var form = HttpUtility.ParseQueryString(request.Body!);
        Assert.AreEqual("authorization_code", form["grant_type"]);
        Assert.AreEqual("the-code", form["code"]);
        Assert.AreEqual(RedirectUri.AbsoluteUri, form["redirect_uri"]);
        Assert.IsNull(form["client_secret"], "The secret is only in the Authorization header.");

        Assert.AreEqual("the-token", token.AccessToken);
        Assert.AreEqual("bearer", token.TokenType);
        Assert.IsNull(token.ExpiresIn);
        Assert.IsNull(token.RefreshToken);
    }

    [TestMethod]
    public async Task ExchangeCodeAsync_ReadsOptionalFields()
    {
        _handler.RespondJson("""{"access_token":"t","token_type":"Bearer","expires_in":3600,"refresh_token":"r"}""");

        var token = await _oauth.ExchangeCodeAsync("c", RedirectUri);

        Assert.AreEqual(TimeSpan.FromHours(1), token.ExpiresIn);
        Assert.AreEqual("r", token.RefreshToken);
    }

    [TestMethod]
    public async Task ExchangeCodeAsync_OAuthError_ThrowsWithCodeAndDescription()
    {
        _handler.Respond(HttpStatusCode.BadRequest, """{"error":"invalid_grant","error_description":"The authorization code has expired."}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseOAuthException>(() => _oauth.ExchangeCodeAsync("old-code", RedirectUri));

        Assert.AreEqual(HttpStatusCode.BadRequest, exception.StatusCode);
        Assert.AreEqual("invalid_grant", exception.Error);
        Assert.AreEqual("The authorization code has expired.", exception.ErrorDescription);
        Assert.AreEqual("The authorization code has expired.", Assert.ContainsSingle(exception.Errors));
        StringAssert.Contains(exception.Message, "invalid_grant");
        Assert.IsNull(exception.RawResponse);
        Assert.IsFalse(exception.ToString().Contains("old-code", StringComparison.Ordinal));
        Assert.IsFalse(exception.ToString().Contains(ClientSecret, StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task ExchangeCodeAsync_ErrorInA200Response_Throws()
    {
        _handler.RespondJson("""{"error":"invalid_client"}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseOAuthException>(() => _oauth.ExchangeCodeAsync("c", RedirectUri));

        Assert.AreEqual("invalid_client", exception.Error);
        Assert.IsNull(exception.ErrorDescription);
    }

    [TestMethod]
    [DataRow(HttpStatusCode.InternalServerError, "<html>oops</html>", "not JSON")]
    [DataRow(HttpStatusCode.OK, "[]", "unexpected body")]
    [DataRow(HttpStatusCode.OK, """{"token_type":"bearer"}""", "no access_token")]
    [DataRow(HttpStatusCode.Unauthorized, "{}", "HTTP 401")]
    public async Task ExchangeCodeAsync_UnusableResponse_Throws(HttpStatusCode status, string body, string expectedMessagePart)
    {
        _handler.Respond(status, configure: r => r.Content = new StringContent(body));

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseOAuthException>(() => _oauth.ExchangeCodeAsync("c", RedirectUri));

        Assert.AreEqual(status, exception.StatusCode);
        StringAssert.Contains(exception.Message, expectedMessagePart);
    }

    [TestMethod]
    public async Task ExchangeCodeAsync_ValidatesArguments()
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _oauth.ExchangeCodeAsync("", RedirectUri));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => _oauth.ExchangeCodeAsync("c", null!));

        Assert.IsEmpty(_handler.Requests);
    }

    [TestMethod]
    public async Task AccessToken_WorksWithTheClient()
    {
        _handler.RespondJson("""{"access_token":"user-token","token_type":"bearer"}""");
        var token = await _oauth.ExchangeCodeAsync("c", RedirectUri);
        _handler.RespondJson("""{"user":{"id":1}}""");

        using var client = new SplitwiseClient(
            new SplitwiseClientOptions { TokenProvider = new StaticTokenProvider(token.AccessToken) }, _handler);
        await client.Users.GetCurrentAsync();

        Assert.AreEqual("Bearer user-token", _handler.Requests[1].Header("Authorization"));
    }

    [TestMethod]
    public void AccessToken_ToStringHidesTheTokens()
    {
        var token = new SplitwiseAccessToken { AccessToken = "secret-access", TokenType = "bearer", RefreshToken = "secret-refresh", ExpiresIn = TimeSpan.FromHours(1) };

        var text = token.ToString();

        Assert.IsFalse(text.Contains("secret", StringComparison.Ordinal), text);
        StringAssert.Contains(text, "HasRefreshToken = True");
    }

    [TestMethod]
    public void Dispose_KeepsACallersHttpClient()
    {
        using var httpClient = new HttpClient(_handler, disposeHandler: false);
        var oauth = new SplitwiseOAuth(ClientId, ClientSecret, httpClient);

        oauth.Dispose();

        Assert.IsFalse(_handler.IsDisposed);
        _ = httpClient.BaseAddress; // still usable
    }
}
