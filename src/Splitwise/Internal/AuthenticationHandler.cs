using System.Net.Http.Headers;
using System.Reflection;

namespace Splitwise.Internal;

/// <summary>
/// Adds the <c>Authorization</c> and <c>User-Agent</c> headers to every request.
/// </summary>
/// <remarks>
/// The access token comes from the token provider on every request, so rotated tokens are picked up. Tokens and API
/// keys are only ever written to the request header, never logged or traced.
/// </remarks>
internal sealed class AuthenticationHandler : DelegatingHandler
{
    internal static readonly string DefaultUserAgent = CreateDefaultUserAgent();

    private readonly string? _apiKey;
    private readonly ISplitwiseTokenProvider? _tokenProvider;
    private readonly string _userAgent;

    /// <param name="options">Validated options. The values are copied, so later changes to the options have no effect.</param>
    /// <param name="innerHandler">The handler that sends the request.</param>
    public AuthenticationHandler(SplitwiseClientOptions options, HttpMessageHandler innerHandler)
        : base(innerHandler)
    {
        _apiKey = options.ApiKey;
        _tokenProvider = options.TokenProvider;
        _userAgent = options.UserAgent ?? DefaultUserAgent;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = _tokenProvider is not null
            ? await _tokenProvider.GetAccessTokenAsync(cancellationToken).ConfigureAwait(false)
            : _apiKey!;
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        request.Headers.UserAgent.Clear();
        if (!request.Headers.UserAgent.TryParseAdd(_userAgent))
        {
            request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private static string CreateDefaultUserAgent()
    {
        var assembly = typeof(AuthenticationHandler).Assembly;
        var packageId = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "PackageId")?.Value ?? "Splitwise";
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var plus = version.IndexOf('+', StringComparison.Ordinal); // drop the "+<commit>" suffix added by SourceLink
        return $"{packageId}/{(plus >= 0 ? version[..plus] : version)}";
    }
}
