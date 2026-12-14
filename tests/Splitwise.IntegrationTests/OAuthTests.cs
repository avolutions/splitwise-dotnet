namespace Splitwise.IntegrationTests;

/// <summary>
/// Sends an invalid authorization code to the OAuth token endpoint with the app credentials from
/// <c>SPLITWISE_CLIENT_ID</c> and <c>SPLITWISE_CLIENT_SECRET</c>.
/// </summary>
/// <remarks>
/// Splitwise answers an invalid code with an HTML 404 page, the same as invalid app credentials, so this test cannot
/// tell whether the credentials were accepted. Only a full sign-in in a browser can show that.
/// </remarks>
[TestClass]
public sealed class OAuthTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ExchangeCode_InvalidCode_ThrowsOAuthException()
    {
        var clientId = Environment.GetEnvironmentVariable("SPLITWISE_CLIENT_ID");
        var clientSecret = Environment.GetEnvironmentVariable("SPLITWISE_CLIENT_SECRET");
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            Assert.Inconclusive("Set SPLITWISE_CLIENT_ID and SPLITWISE_CLIENT_SECRET to run the OAuth test.");
        }
        using var oauth = new SplitwiseOAuth(clientId, clientSecret);

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseOAuthException>(
            () => oauth.ExchangeCodeAsync("invalid-code", new Uri("https://localhost/callback"), TestContext.CancellationToken));

        TestContext.WriteLine($"HTTP {(int)exception.StatusCode}: {exception.Message}");
    }
}
