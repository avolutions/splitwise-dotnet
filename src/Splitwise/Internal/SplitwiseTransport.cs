using System.Text.Json.Serialization.Metadata;

namespace Splitwise.Internal;

/// <summary>
/// Sends requests to the Splitwise API: resolves relative paths against the base address, applies the timeout and
/// runs the handler chain (authentication, then the inner handler).
/// </summary>
internal sealed class SplitwiseTransport : IDisposable
{
    private readonly HttpMessageInvoker _invoker;
    private readonly Uri _baseAddress;
    private readonly TimeSpan _timeout;

    /// <param name="options">Validated options. The values are copied.</param>
    /// <param name="innerHandler">
    /// The handler that sends requests over the network. It is disposed with the transport, so pass an
    /// <see cref="HttpClientAdapter"/> for an <see cref="HttpClient"/> the caller owns.
    /// </param>
    public SplitwiseTransport(SplitwiseClientOptions options, HttpMessageHandler innerHandler)
    {
        _invoker = new HttpMessageInvoker(new AuthenticationHandler(options, innerHandler), disposeHandler: true);
        var address = options.BaseAddress.AbsoluteUri;
        _baseAddress = new Uri(address.EndsWith('/') ? address : address + "/");
        _timeout = options.Timeout;
    }

    /// <summary>
    /// Sends a request. A relative request URI such as <c>get_current_user</c> is resolved against the base address.
    /// </summary>
    /// <exception cref="TaskCanceledException">The request timed out; the inner exception is a <see cref="TimeoutException"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        WithTimeoutAsync(token => _invoker.SendAsync(Resolve(request), token), cancellationToken);

    /// <summary>
    /// Sends a request and reads the response as <typeparamref name="T"/>. The timeout covers reading the body too.
    /// </summary>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request, see <see cref="ResponseReader.ReadAsync"/>.</exception>
    /// <exception cref="TaskCanceledException">The request timed out; the inner exception is a <see cref="TimeoutException"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task<T> SendAsync<T>(HttpRequestMessage request, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken) =>
        WithTimeoutAsync(
            async token =>
            {
                using var response = await _invoker.SendAsync(Resolve(request), token).ConfigureAwait(false);
                return await ResponseReader.ReadAsync(response, typeInfo, token).ConfigureAwait(false);
            },
            cancellationToken);

    public void Dispose() => _invoker.Dispose();

    private HttpRequestMessage Resolve(HttpRequestMessage request)
    {
        if (request.RequestUri is { IsAbsoluteUri: false } relative)
        {
            request.RequestUri = new Uri(_baseAddress, relative);
        }
        return request;
    }

    private async Task<T> WithTimeoutAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (_timeout != Timeout.InfiniteTimeSpan)
        {
            timeout.CancelAfter(_timeout);
        }

        try
        {
            return await operation(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            // Same shape as HttpClient's own timeout, so existing timeout handling keeps working.
            var message = $"The request was canceled after the configured timeout of {_timeout.TotalSeconds} seconds.";
            throw new TaskCanceledException(message, new TimeoutException(message, exception));
        }
    }
}
