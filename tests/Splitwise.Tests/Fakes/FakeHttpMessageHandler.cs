using System.Net;
using System.Text;

namespace Splitwise.Tests.Fakes;

/// <summary>
/// An HTTP handler for tests: records every request and answers with queued responses, in order.
/// </summary>
internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> _responses = new();
    private readonly List<RecordedRequest> _requests = [];
    private readonly Lock _lock = new();

    /// <summary>The requests sent so far, in order.</summary>
    public IReadOnlyList<RecordedRequest> Requests
    {
        get
        {
            lock (_lock)
            {
                return [.. _requests];
            }
        }
    }

    public bool IsDisposed { get; private set; }

    /// <summary>Queues a response with the given status and JSON body.</summary>
    public FakeHttpMessageHandler Respond(HttpStatusCode status, string? json = null, Action<HttpResponseMessage>? configure = null) =>
        Respond((_, _) =>
        {
            var response = new HttpResponseMessage(status);
            if (json is not null)
            {
                response.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }
            configure?.Invoke(response);
            return Task.FromResult(response);
        });

    /// <summary>Queues a JSON response with status 200.</summary>
    public FakeHttpMessageHandler RespondJson(string json) => Respond(HttpStatusCode.OK, json);

    /// <summary>Queues a custom response, for example one that throws or waits for cancellation.</summary>
    public FakeHttpMessageHandler Respond(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    {
        lock (_lock)
        {
            _responses.Enqueue(respond);
        }
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        // Read the body now: the caller may dispose the request after sending.
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond;
        lock (_lock)
        {
            // Request and content headers (such as Content-Type) in one dictionary, compared case-insensitively.
            var headers = request.Headers.NonValidated.ToDictionary(h => h.Key, h => h.Value.ToString(), StringComparer.OrdinalIgnoreCase);
            if (request.Content is not null)
            {
                foreach (var header in request.Content.Headers.NonValidated)
                {
                    headers[header.Key] = header.Value.ToString();
                }
            }
            _requests.Add(new RecordedRequest(request.Method, request.RequestUri!, headers, body));
            respond = _responses.Count > 0
                ? _responses.Dequeue()
                : throw new InvalidOperationException($"No response queued for {request.Method} {request.RequestUri}.");
        }

        var response = await respond(request, cancellationToken);
        response.RequestMessage = request;
        return response;
    }

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }
}

/// <summary>A request as the fake handler saw it.</summary>
internal sealed record RecordedRequest(HttpMethod Method, Uri Uri, IReadOnlyDictionary<string, string> Headers, string? Body)
{
    public string? Header(string name) => Headers.TryGetValue(name, out var value) ? value : null;
}
