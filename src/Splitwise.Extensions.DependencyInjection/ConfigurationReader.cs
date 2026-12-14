using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace Splitwise.Extensions.DependencyInjection;

/// <summary>
/// Reads <see cref="SplitwiseClientOptions"/> from configuration. Written by hand instead of using the configuration
/// binder, so the package needs no reflection (Native AOT) and no further dependency.
/// </summary>
internal static class ConfigurationReader
{
    /// <exception cref="InvalidOperationException">A value has the wrong format.</exception>
    public static void Apply(IConfiguration configuration, SplitwiseClientOptions options)
    {
        if (configuration[nameof(options.ApiKey)] is { } apiKey)
        {
            options.ApiKey = apiKey;
        }
        if (configuration[nameof(options.BaseAddress)] is { } baseAddress)
        {
            options.BaseAddress = Uri.TryCreate(baseAddress, UriKind.Absolute, out var uri)
                ? uri
                : throw Invalid(configuration, nameof(options.BaseAddress), "an absolute URI");
        }
        if (configuration[nameof(options.Timeout)] is { } timeout)
        {
            options.Timeout = TimeSpan.TryParse(timeout, CultureInfo.InvariantCulture, out var value)
                ? value
                : throw Invalid(configuration, nameof(options.Timeout), "a time span such as 00:00:30");
        }
        if (configuration[nameof(options.MaxRetries)] is { } maxRetries)
        {
            options.MaxRetries = int.TryParse(maxRetries, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : throw Invalid(configuration, nameof(options.MaxRetries), "a whole number");
        }
        if (configuration[nameof(options.UserAgent)] is { } userAgent)
        {
            options.UserAgent = userAgent;
        }
    }

    // The value is not included: the section may hold the API key.
    private static InvalidOperationException Invalid(IConfiguration configuration, string key, string expected) =>
        new($"The Splitwise setting '{Path(configuration, key)}' must be {expected}.");

    private static string Path(IConfiguration configuration, string key) =>
        configuration is IConfigurationSection section ? $"{section.Path}:{key}" : key;
}
