namespace Splitwise.Internal;

/// <summary>
/// Sends requests through an <see cref="HttpClient"/> that belongs to the caller, so the client's own handlers
/// (such as the authentication handler) can run in front of it.
/// </summary>
/// <remarks>Disposing the adapter never disposes the caller's <see cref="HttpClient"/>.</remarks>
internal sealed class HttpClientAdapter(HttpClient httpClient) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        httpClient.SendAsync(request, cancellationToken);
}
