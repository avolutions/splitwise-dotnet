using System.Net;
using System.Text.Json.Serialization.Metadata;
using Splitwise.Internal.Json;

namespace Splitwise.Internal;

/// <summary>
/// Sends requests to the Splitwise API: resolves relative paths against the base address, applies the timeout,
/// retries GET requests after transient failures and runs the handler chain (authentication, then the inner handler).
/// </summary>
internal sealed class SplitwiseTransport : IDisposable
{
    private static readonly TimeSpan BaseRetryDelay = TimeSpan.FromSeconds(1);

    private readonly HttpMessageInvoker _invoker;
    private readonly Uri _baseAddress;
    private readonly TimeSpan _timeout;
    private readonly int _maxRetries;
    private readonly TimeProvider _timeProvider;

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
        _maxRetries = options.MaxRetries;
        _timeProvider = options.TimeProvider;
    }

    /// <summary>
    /// Sends a single request, without retries. A relative request URI such as <c>get_current_user</c> is resolved
    /// against the base address.
    /// </summary>
    /// <exception cref="TaskCanceledException">The request timed out; the inner exception is a <see cref="TimeoutException"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        WithTimeoutAsync(token => _invoker.SendAsync(Resolve(request), token), cancellationToken);

    /// <summary>
    /// Sends a request and reads the response as <typeparamref name="T"/>.
    /// </summary>
    /// <param name="createRequest">
    /// Creates the request. Called again for every retry, because a request message can only be sent once.
    /// </param>
    /// <param name="typeInfo">The JSON metadata for the response.</param>
    /// <param name="cancellationToken">Cancels the request and any wait between retries.</param>
    /// <remarks>
    /// GET requests are retried up to <see cref="SplitwiseClientOptions.MaxRetries"/> times after HTTP 429, HTTP 503
    /// or a network error. The wait honors <c>Retry-After</c>; without it the wait doubles from about one second.
    /// A server that asks for a longer wait than the timeout is not waited for: its error is thrown right away.
    /// Every attempt has its own timeout, which also covers reading the body.
    /// </remarks>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request, see <see cref="ResponseReader.ReadAsync"/>.</exception>
    /// <exception cref="HttpRequestException">The request failed on the network, after all retries.</exception>
    /// <exception cref="TaskCanceledException">The request timed out; the inner exception is a <see cref="TimeoutException"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public async Task<T> SendAsync<T>(Func<HttpRequestMessage> createRequest, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken)
    {
        var next = createRequest();
        using var operation = SplitwiseTelemetry.Start(next, _timeProvider);
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                using var request = Resolve(next ?? createRequest());
                next = null;
                var canRetry = request.Method == HttpMethod.Get && attempt < _maxRetries;
                HttpStatusCode? status = null;

                var (done, result, retryDelay) = await WithTimeoutAsync(
                    async token =>
                    {
                        HttpResponseMessage response;
                        try
                        {
                            response = await _invoker.SendAsync(request, token).ConfigureAwait(false);
                        }
                        catch (HttpRequestException) when (canRetry && !token.IsCancellationRequested)
                        {
                            return (false, default(T), Backoff(attempt));
                        }

                        using (response)
                        {
                            status = response.StatusCode;
                            if (canRetry && response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
                            {
                                var delay = ResponseReader.RetryAfter(response, _timeProvider) ?? Backoff(attempt);
                                if (_timeout == Timeout.InfiniteTimeSpan || delay <= _timeout)
                                {
                                    return (false, default(T), delay);
                                }
                            }

                            return (true, await ResponseReader.ReadAsync(response, typeInfo, token, _timeProvider).ConfigureAwait(false), TimeSpan.Zero);
                        }
                    },
                    cancellationToken).ConfigureAwait(false);

                if (done)
                {
                    operation.Succeeded(status!.Value);
                    return result!;
                }

                operation.Retrying(status, retryDelay);
                await Task.Delay(retryDelay, _timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            operation.Failed(exception);
            throw;
        }
        finally
        {
            next?.Dispose();
        }
    }

    /// <summary>
    /// Sends a request whose response only reports success, such as a delete. The body is checked for errors and
    /// <c>"success": false</c> like in <see cref="SendAsync{T}"/>, but not mapped to a type, so its other contents
    /// do not matter (Splitwise sends <c>"errors"</c> both as <c>{}</c> and as <c>[]</c>).
    /// </summary>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request or reported that it failed.</exception>
    public Task SendAsync(Func<HttpRequestMessage> createRequest, CancellationToken cancellationToken) =>
        SendAsync(createRequest, SplitwiseJsonContext.Default.JsonElement, cancellationToken);

    public void Dispose() => _invoker.Dispose();

    // 1 s, 2 s, 4 s, ... with up to 20 % random variation, so many clients do not retry in lockstep.
    private static TimeSpan Backoff(int attempt) =>
        BaseRetryDelay * Math.Pow(2, attempt) * (0.8 + (Random.Shared.NextDouble() * 0.4));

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
        using var timeout = _timeout == Timeout.InfiniteTimeSpan
            ? new CancellationTokenSource()
            : new CancellationTokenSource(_timeout, _timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            return await operation(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            // Same shape as HttpClient's own timeout, so existing timeout handling keeps working.
            var message = $"The request was canceled after the configured timeout of {_timeout.TotalSeconds} seconds.";
            throw new TaskCanceledException(message, new TimeoutException(message, exception));
        }
    }
}
