using System.Net;
using Splitwise.Internal;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class SplitwiseClientTests
{
    public TestContext TestContext { get; set; } = null!;

    private static async Task<RecordedRequest> SendOneAsync(SplitwiseClient client, FakeHttpMessageHandler handler, string path = "get_current_user")
    {
        handler.RespondJson("{}");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        using var response = await client.Transport.SendAsync(request, CancellationToken.None);
        return handler.Requests[^1];
    }

    [TestMethod]
    public async Task ApiKey_IsSentAsBearerToken()
    {
        using var handler = new FakeHttpMessageHandler();
        using var client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "my-key" }, handler);

        var request = await SendOneAsync(client, handler);

        Assert.AreEqual("Bearer my-key", request.Header("Authorization"));
    }

    [TestMethod]
    public async Task TokenProvider_IsCalledForEveryRequest()
    {
        var provider = new CountingTokenProvider();
        using var handler = new FakeHttpMessageHandler();
        using var client = new SplitwiseClient(new SplitwiseClientOptions { TokenProvider = provider }, handler);

        var first = await SendOneAsync(client, handler);
        var second = await SendOneAsync(client, handler);

        Assert.AreEqual("Bearer token-1", first.Header("Authorization"));
        Assert.AreEqual("Bearer token-2", second.Header("Authorization"));
    }

    [TestMethod]
    public async Task UserAgent_DefaultsToPackageIdAndVersion()
    {
        using var handler = new FakeHttpMessageHandler();
        using var client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key" }, handler);

        var request = await SendOneAsync(client, handler);

        Assert.AreEqual(AuthenticationHandler.DefaultUserAgent, request.Header("User-Agent"));
        StringAssert.StartsWith(AuthenticationHandler.DefaultUserAgent, "Avolutions.Splitwise/");
        Assert.DoesNotContain("+", AuthenticationHandler.DefaultUserAgent);
    }

    [TestMethod]
    [DataRow("MyApp/1.2")]
    [DataRow("My App (contact: ops)")]
    public async Task UserAgent_UsesTheOption(string userAgent)
    {
        using var handler = new FakeHttpMessageHandler();
        using var client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key", UserAgent = userAgent }, handler);

        var request = await SendOneAsync(client, handler);

        Assert.AreEqual(userAgent, request.Header("User-Agent"));
    }

    [TestMethod]
    [DataRow("https://secure.splitwise.com/api/v3.0/")]
    [DataRow("https://secure.splitwise.com/api/v3.0")]
    public async Task RelativePaths_AreResolvedAgainstTheBaseAddress(string baseAddress)
    {
        using var handler = new FakeHttpMessageHandler();
        using var client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key", BaseAddress = new Uri(baseAddress) }, handler);

        var request = await SendOneAsync(client, handler, "get_group/42");

        Assert.AreEqual(new Uri("https://secure.splitwise.com/api/v3.0/get_group/42"), request.Uri);
    }

    [TestMethod]
    public async Task OptionChangesAfterConstruction_HaveNoEffect()
    {
        var options = new SplitwiseClientOptions { ApiKey = "original" };
        using var handler = new FakeHttpMessageHandler();
        using var client = new SplitwiseClient(options, handler);

        options.ApiKey = "changed";
        var request = await SendOneAsync(client, handler);

        Assert.AreEqual("Bearer original", request.Header("Authorization"));
    }

    [TestMethod]
    public void Constructor_ValidatesOptions()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new SplitwiseClient(new SplitwiseClientOptions()));
        Assert.ThrowsExactly<ArgumentException>(() => new SplitwiseClient(" "));
        Assert.ThrowsExactly<ArgumentNullException>(() => new SplitwiseClient((SplitwiseClientOptions)null!));
        using var httpClient = new HttpClient();
        Assert.ThrowsExactly<ArgumentException>(() => new SplitwiseClient(httpClient, new SplitwiseClientOptions()));
        Assert.ThrowsExactly<ArgumentNullException>(() => new SplitwiseClient(null!, new SplitwiseClientOptions { ApiKey = "key" }));
    }

    [TestMethod]
    public void PublicConstructors_CreateClients()
    {
        using var fromKey = new SplitwiseClient("key");
        using var fromOptions = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key" });

        Assert.IsNotNull(fromKey.Transport);
        Assert.IsNotNull(fromOptions.Transport);
    }

    [TestMethod]
    public void Dispose_DisposesAnOwnedHandler()
    {
        var handler = new FakeHttpMessageHandler();
        var client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key" }, handler);

        client.Dispose();

        Assert.IsTrue(handler.IsDisposed);
    }

    [TestMethod]
    public async Task Dispose_DoesNotDisposeAnInjectedHttpClient()
    {
        using var handler = new FakeHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var client = new SplitwiseClient(httpClient, new SplitwiseClientOptions { ApiKey = "key" });

        await SendOneAsync(client, handler);
        client.Dispose();

        Assert.IsFalse(handler.IsDisposed);
        handler.RespondJson("{}");
        using var response = await httpClient.GetAsync(new Uri("https://example.com/"), TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task InjectedHttpClient_GetsAuthenticationAndUserAgent()
    {
        using var handler = new FakeHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Other/1.0");
        using var client = new SplitwiseClient(httpClient, new SplitwiseClientOptions { ApiKey = "key" });

        var request = await SendOneAsync(client, handler);

        Assert.AreEqual("Bearer key", request.Header("Authorization"));
        Assert.AreEqual(AuthenticationHandler.DefaultUserAgent, request.Header("User-Agent"));
    }

    [TestMethod]
    public async Task Timeout_ThrowsTaskCanceledExceptionWithTimeoutException()
    {
        using var handler = new FakeHttpMessageHandler();
        handler.Respond(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key", Timeout = TimeSpan.FromMilliseconds(50) }, handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("get_current_user", UriKind.Relative));

        var exception = await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => client.Transport.SendAsync(request, CancellationToken.None));

        Assert.IsInstanceOfType<TimeoutException>(exception.InnerException);
    }

    [TestMethod]
    public async Task Cancellation_PassesThroughUnchanged()
    {
        using var handler = new FakeHttpMessageHandler();
        handler.Respond(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key" }, handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("get_current_user", UriKind.Relative));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        var exception = await Assert.ThrowsAsync<OperationCanceledException>(() => client.Transport.SendAsync(request, cancellation.Token));

        Assert.IsTrue(cancellation.IsCancellationRequested);
        Assert.IsNotInstanceOfType<TimeoutException>(exception.InnerException);
    }

    private sealed class CountingTokenProvider : ISplitwiseTokenProvider
    {
        private int _calls;

        public ValueTask<string> GetAccessTokenAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult($"token-{Interlocked.Increment(ref _calls)}");
    }
}
