namespace Splitwise;

/// <summary>
/// Settings for a Splitwise client.
/// </summary>
/// <remarks>
/// Set exactly one authentication source: <see cref="ApiKey"/> for a personal API key, or
/// <see cref="TokenProvider"/> for OAuth 2 access tokens.
/// </remarks>
public sealed class SplitwiseClientOptions
{
    /// <summary>
    /// The default <see cref="BaseAddress"/>: <c>https://secure.splitwise.com/api/v3.0/</c>.
    /// </summary>
    public static Uri DefaultBaseAddress { get; } = new("https://secure.splitwise.com/api/v3.0/");

    /// <summary>
    /// A personal API key from the app's page on <c>https://secure.splitwise.com/apps</c>.
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// Supplies OAuth 2 access tokens. Use this instead of <see cref="ApiKey"/> when acting for other users.
    /// </summary>
    public ISplitwiseTokenProvider? TokenProvider { get; set; }

    /// <summary>
    /// The base address of the API. Defaults to <see cref="DefaultBaseAddress"/>.
    /// </summary>
    public Uri BaseAddress { get; set; } = DefaultBaseAddress;

    /// <summary>
    /// The timeout for a single request. Defaults to 100 seconds. <see cref="Timeout.InfiniteTimeSpan"/> disables it.
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(100);

    /// <summary>
    /// How often a failed GET request is retried after HTTP 429, HTTP 503 or a transient network error.
    /// Defaults to 2. Other methods are never retried.
    /// </summary>
    public int MaxRetries { get; set; } = 2;

    /// <summary>
    /// The <c>User-Agent</c> header. Defaults to the package name and version.
    /// </summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// The clock for timeouts and retry delays. Only tests replace it, to run without real waiting.
    /// </summary>
    internal TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    /// <summary>
    /// Checks that the options are complete and consistent.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Neither or both of <see cref="ApiKey"/> and <see cref="TokenProvider"/> are set, or another option has an
    /// invalid value. The message names the option.
    /// </exception>
    public void Validate()
    {
        var hasApiKey = !string.IsNullOrWhiteSpace(ApiKey);
        if (hasApiKey == (TokenProvider is not null))
        {
            throw new ArgumentException(
                hasApiKey
                    ? $"Set either {nameof(ApiKey)} or {nameof(TokenProvider)}, not both."
                    : $"Set {nameof(ApiKey)} or {nameof(TokenProvider)} to authenticate with the Splitwise API.",
                hasApiKey ? nameof(TokenProvider) : nameof(ApiKey));
        }

        if (BaseAddress is null || !BaseAddress.IsAbsoluteUri || (BaseAddress.Scheme != Uri.UriSchemeHttps && BaseAddress.Scheme != Uri.UriSchemeHttp))
        {
            throw new ArgumentException($"{nameof(BaseAddress)} must be an absolute http or https address.", nameof(BaseAddress));
        }

        if (Timeout <= TimeSpan.Zero && Timeout != System.Threading.Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentException($"{nameof(Timeout)} must be positive or Timeout.InfiniteTimeSpan.", nameof(Timeout));
        }

        if (MaxRetries < 0)
        {
            throw new ArgumentException($"{nameof(MaxRetries)} must not be negative.", nameof(MaxRetries));
        }

        if (UserAgent is not null && string.IsNullOrWhiteSpace(UserAgent))
        {
            throw new ArgumentException($"{nameof(UserAgent)} must not be empty. Leave it null to use the default.", nameof(UserAgent));
        }
    }
}
