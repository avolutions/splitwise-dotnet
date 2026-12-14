using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class DependencyInjectionTests : IDisposable
{
    private readonly FakeHttpMessageHandler _handler = new();

    public void Dispose() => _handler.Dispose();

    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    // Registers the client with the fake handler as the network.
    private ServiceProvider Build(Action<IServiceCollection> register)
    {
        var services = new ServiceCollection();
        register(services);
        services.Configure<HttpClientFactoryOptions>(
            SplitwiseServiceCollectionExtensions.HttpClientName,
            options => options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = _handler));
        return services.BuildServiceProvider(validateScopes: true);
    }

    private static void ValidateOnStart(IServiceProvider provider) =>
        provider.GetRequiredService<IStartupValidator>().Validate();

    [TestMethod]
    public async Task AddSplitwiseClient_WithCode_ResolvesAWorkingClient()
    {
        using var provider = Build(services => services.AddSplitwiseClient(options => options.ApiKey = "key"));
        _handler.RespondJson("""{"user":{"id":1,"first_name":"Ada"}}""");

        ValidateOnStart(provider);
        var client = provider.GetRequiredService<ISplitwiseClient>();
        var user = await client.Users.GetCurrentAsync();

        Assert.AreEqual("Ada", user.FirstName);
        var request = Assert.ContainsSingle(_handler.Requests);
        Assert.AreEqual("Bearer key", request.Header("Authorization"));
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_current_user", request.Uri.AbsoluteUri);
    }

    [TestMethod]
    public void AddSplitwiseClient_RegistersTheConcreteTypeToo()
    {
        using var provider = Build(services => services.AddSplitwiseClient(options => options.ApiKey = "key"));

        Assert.IsInstanceOfType<SplitwiseClient>(provider.GetRequiredService<SplitwiseClient>());
    }

    [TestMethod]
    public async Task AddSplitwiseClient_WithConfiguration_ReadsEverySetting()
    {
        var configuration = Configuration(new()
        {
            ["Splitwise:ApiKey"] = "from-config",
            ["Splitwise:BaseAddress"] = "https://example.com/api/",
            ["Splitwise:Timeout"] = "00:00:30",
            ["Splitwise:MaxRetries"] = "0",
            ["Splitwise:UserAgent"] = "MyApp/1.0",
        });
        using var provider = Build(services => services.AddSplitwiseClient(configuration.GetSection("Splitwise")));
        _handler.Respond(HttpStatusCode.ServiceUnavailable);

        ValidateOnStart(provider);
        var options = provider.GetRequiredService<IOptions<SplitwiseClientOptions>>().Value;
        await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => provider.GetRequiredService<ISplitwiseClient>().Other.GetCurrenciesAsync());

        Assert.AreEqual("from-config", options.ApiKey);
        Assert.AreEqual(new Uri("https://example.com/api/"), options.BaseAddress);
        Assert.AreEqual(TimeSpan.FromSeconds(30), options.Timeout);
        Assert.AreEqual(0, options.MaxRetries);
        Assert.AreEqual("MyApp/1.0", options.UserAgent);
        var request = Assert.ContainsSingle(_handler.Requests, "MaxRetries = 0 from configuration means no retry.");
        Assert.AreEqual("https://example.com/api/get_currencies", request.Uri.AbsoluteUri);
        Assert.AreEqual("MyApp/1.0", request.Header("User-Agent"));
    }

    [TestMethod]
    public void AddSplitwiseClient_WithConfiguration_MissingKeysKeepDefaults()
    {
        var configuration = Configuration(new() { ["Splitwise:ApiKey"] = "key" });
        using var provider = Build(services => services.AddSplitwiseClient(configuration.GetSection("Splitwise")));

        var options = provider.GetRequiredService<IOptions<SplitwiseClientOptions>>().Value;

        Assert.AreEqual(SplitwiseClientOptions.DefaultBaseAddress, options.BaseAddress);
        Assert.AreEqual(TimeSpan.FromSeconds(100), options.Timeout);
        Assert.AreEqual(2, options.MaxRetries);
        Assert.IsNull(options.UserAgent);
    }

    [TestMethod]
    public void AddSplitwiseClient_CodeRunsAfterConfiguration()
    {
        var configuration = Configuration(new() { ["Splitwise:ApiKey"] = "from-config", ["Splitwise:MaxRetries"] = "5" });
        using var provider = Build(services => services.AddSplitwiseClient(configuration.GetSection("Splitwise"), options => options.MaxRetries = 1));

        var options = provider.GetRequiredService<IOptions<SplitwiseClientOptions>>().Value;

        Assert.AreEqual("from-config", options.ApiKey);
        Assert.AreEqual(1, options.MaxRetries);
    }

    [TestMethod]
    [DataRow("BaseAddress", "not a uri", "Splitwise:BaseAddress")]
    [DataRow("Timeout", "soon", "Splitwise:Timeout")]
    [DataRow("MaxRetries", "two", "Splitwise:MaxRetries")]
    public void AddSplitwiseClient_InvalidConfigurationValue_FailsAtStartupWithoutTheValue(string key, string value, string path)
    {
        var configuration = Configuration(new() { ["Splitwise:ApiKey"] = "secret", [$"Splitwise:{key}"] = value });
        using var provider = Build(services => services.AddSplitwiseClient(configuration.GetSection("Splitwise")));

        var exception = Assert.Throws<Exception>(() => ValidateOnStart(provider));

        var message = exception.ToString();
        StringAssert.Contains(message, path);
        Assert.IsFalse(message.Contains(value, StringComparison.Ordinal), "The invalid value is not echoed.");
        Assert.IsFalse(message.Contains("secret", StringComparison.Ordinal), "The API key is not echoed.");
    }

    [TestMethod]
    public void AddSplitwiseClient_WithoutAuthentication_FailsAtStartup()
    {
        using var provider = Build(services => services.AddSplitwiseClient(_ => { }));

        var exception = Assert.ThrowsExactly<OptionsValidationException>(() => ValidateOnStart(provider));

        StringAssert.Contains(exception.Message, "Invalid Splitwise client options");
        StringAssert.Contains(exception.Message, "ApiKey");
    }

    [TestMethod]
    public void AddSplitwiseClient_WithInvalidOptions_FailsAtStartup()
    {
        using var provider = Build(services => services.AddSplitwiseClient(options =>
        {
            options.ApiKey = "key";
            options.MaxRetries = -1;
        }));

        Assert.ThrowsExactly<OptionsValidationException>(() => ValidateOnStart(provider));
    }

    [TestMethod]
    public async Task AddSplitwiseClient_UsesATokenProviderFromTheContainer()
    {
        using var provider = Build(services =>
        {
            services.AddSingleton<ISplitwiseTokenProvider>(new StaticTokenProvider("oauth-token"));
            services.AddSplitwiseClient(_ => { });
        });
        _handler.RespondJson("""{"currencies":[]}""");

        ValidateOnStart(provider);
        await provider.GetRequiredService<ISplitwiseClient>().Other.GetCurrenciesAsync();

        Assert.AreEqual("Bearer oauth-token", Assert.ContainsSingle(_handler.Requests).Header("Authorization"));
    }

    [TestMethod]
    public async Task AddSplitwiseClient_AnApiKeyWinsOverAContainerTokenProvider()
    {
        using var provider = Build(services =>
        {
            services.AddSingleton<ISplitwiseTokenProvider>(new StaticTokenProvider("oauth-token"));
            services.AddSplitwiseClient(options => options.ApiKey = "key");
        });
        _handler.RespondJson("""{"currencies":[]}""");

        ValidateOnStart(provider);
        await provider.GetRequiredService<ISplitwiseClient>().Other.GetCurrenciesAsync();

        Assert.AreEqual("Bearer key", Assert.ContainsSingle(_handler.Requests).Header("Authorization"));
    }

    [TestMethod]
    public async Task AddSplitwiseClient_HandlersAddedToTheBuilderRun()
    {
        var seen = new List<string>();
        using var provider = Build(services => services
            .AddSplitwiseClient(options => options.ApiKey = "key")
            .AddHttpMessageHandler(() => new RecordingHandler(seen)));
        _handler.RespondJson("""{"currencies":[]}""");

        await provider.GetRequiredService<ISplitwiseClient>().Other.GetCurrenciesAsync();

        Assert.AreEqual("Bearer key", Assert.ContainsSingle(seen), "Custom handlers run after authentication.");
    }

    [TestMethod]
    public void AddSplitwiseClient_TurnsOffTheHttpClientTimeout()
    {
        using var provider = Build(services => services.AddSplitwiseClient(options => options.ApiKey = "key"));

        using var httpClient = provider.GetRequiredService<IHttpClientFactory>().CreateClient(SplitwiseServiceCollectionExtensions.HttpClientName);

        Assert.AreEqual(Timeout.InfiniteTimeSpan, httpClient.Timeout);
    }

    [TestMethod]
    public void AddSplitwiseClient_NullArguments_Throw()
    {
        var services = new ServiceCollection();

        Assert.ThrowsExactly<ArgumentNullException>(() => services.AddSplitwiseClient((Action<SplitwiseClientOptions>)null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => services.AddSplitwiseClient((IConfiguration)null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ((IServiceCollection)null!).AddSplitwiseClient(_ => { }));
    }

    private sealed class RecordingHandler(List<string> seen) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            seen.Add(request.Headers.Authorization?.ToString() ?? "");
            return base.SendAsync(request, cancellationToken);
        }
    }
}
