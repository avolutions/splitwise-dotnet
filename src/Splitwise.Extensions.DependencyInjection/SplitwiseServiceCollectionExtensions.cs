using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Splitwise;
using Splitwise.Extensions.DependencyInjection;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers the Splitwise client with dependency injection.
/// </summary>
public static class SplitwiseServiceCollectionExtensions
{
    /// <summary>The name of the <see cref="HttpClient"/> the Splitwise client uses.</summary>
    public const string HttpClientName = "Splitwise";

    /// <summary>
    /// Registers <see cref="ISplitwiseClient"/> and <see cref="SplitwiseClient"/>, configured in code.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the options, for example <see cref="SplitwiseClientOptions.ApiKey"/>.</param>
    /// <returns>The builder of the client's <see cref="HttpClient"/>, to add handlers or resilience.</returns>
    /// <remarks>
    /// The options are validated when the host starts. If neither <see cref="SplitwiseClientOptions.ApiKey"/> nor
    /// <see cref="SplitwiseClientOptions.TokenProvider"/> is set, an <see cref="ISplitwiseTokenProvider"/> registered
    /// in the container is used; register it as a singleton.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="configure"/> is null.</exception>
    public static IHttpClientBuilder AddSplitwiseClient(this IServiceCollection services, Action<SplitwiseClientOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        return AddCore(services, configure);
    }

    /// <summary>
    /// Registers <see cref="ISplitwiseClient"/> and <see cref="SplitwiseClient"/>, configured from a configuration
    /// section such as <c>Splitwise</c> in <c>appsettings.json</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">
    /// The section with the keys <c>ApiKey</c>, <c>BaseAddress</c>, <c>Timeout</c> (for example <c>00:00:30</c>),
    /// <c>MaxRetries</c> and <c>UserAgent</c>. Missing keys keep their defaults.
    /// </param>
    /// <param name="configure">Changes the options after the section was applied, for example to set a token provider.</param>
    /// <returns>The builder of the client's <see cref="HttpClient"/>, to add handlers or resilience.</returns>
    /// <remarks>
    /// The options are validated when the host starts; a value that cannot be read fails the same way. If neither
    /// <see cref="SplitwiseClientOptions.ApiKey"/> nor <see cref="SplitwiseClientOptions.TokenProvider"/> is set, an
    /// <see cref="ISplitwiseTokenProvider"/> registered in the container is used; register it as a singleton.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="configuration"/> is null.</exception>
    public static IHttpClientBuilder AddSplitwiseClient(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<SplitwiseClientOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        return AddCore(services, options =>
        {
            ConfigurationReader.Apply(configuration, options);
            configure?.Invoke(options);
        });
    }

    private static IHttpClientBuilder AddCore(IServiceCollection services, Action<SplitwiseClientOptions> configure)
    {
        services.AddOptions<SplitwiseClientOptions>()
            .Configure(configure)
            .PostConfigure<IServiceProvider>(static (options, provider) =>
            {
                if (options.ApiKey is null && options.TokenProvider is null)
                {
                    options.TokenProvider = provider.GetService<ISplitwiseTokenProvider>();
                }
            })
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<SplitwiseClientOptions>, SplitwiseClientOptionsValidator>());

        // The client applies its own Timeout to every attempt, so HttpClient's timeout is turned off.
        var builder = services
            .AddHttpClient<ISplitwiseClient, SplitwiseClient>(
                HttpClientName,
                static (httpClient, provider) => new SplitwiseClient(httpClient, provider.GetRequiredService<IOptions<SplitwiseClientOptions>>().Value))
            .ConfigureHttpClient(static httpClient => httpClient.Timeout = Timeout.InfiniteTimeSpan);

        services.TryAddTransient(static provider => (SplitwiseClient)provider.GetRequiredService<ISplitwiseClient>());
        return builder;
    }
}
