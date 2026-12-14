using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Time.Testing;
using Splitwise.Generated;
using Splitwise.Internal.Json;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class RetryTests : IDisposable
{
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(250);

    private readonly FakeTimeProvider _time = new();
    private readonly FakeHttpMessageHandler _handler = new();
    private readonly List<DateTimeOffset> _requestTimes = [];

    public void Dispose() => _handler.Dispose();

    private SplitwiseClient CreateClient(int maxRetries = 2, TimeSpan? timeout = null) =>
        new(new SplitwiseClientOptions
        {
            ApiKey = "key",
            MaxRetries = maxRetries,
            Timeout = timeout ?? TimeSpan.FromSeconds(100),
            TimeProvider = _time,
        }, _handler);

    private static Task<GetExpensesResponse> GetAsync(SplitwiseClient client, CancellationToken cancellationToken = default) =>
        client.Transport.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, new Uri("get_expenses", UriKind.Relative)),
            SplitwiseJsonContext.Default.GetExpensesResponse,
            cancellationToken);

    private static Task<CreateCommentResponse> PostAsync(SplitwiseClient client) =>
        client.Transport.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, new Uri("create_comment", UriKind.Relative)),
            SplitwiseJsonContext.Default.CreateCommentResponse,
            CancellationToken.None);

    // Queues a response and records the (fake) time at which it was requested.
    private void Respond(HttpStatusCode status, string? json = null, Action<HttpResponseMessage>? configure = null) =>
        _handler.Respond((_, _) =>
        {
            _requestTimes.Add(_time.GetUtcNow());
            var response = new HttpResponseMessage(status);
            if (json is not null)
            {
                response.Content = new StringContent(json);
            }
            configure?.Invoke(response);
            return Task.FromResult(response);
        });

    private void RespondNetworkError() =>
        _handler.Respond((_, _) =>
        {
            _requestTimes.Add(_time.GetUtcNow());
            throw new HttpRequestException("Connection reset");
        });

    // Moves the fake clock forward in small steps until the task completes (at most ten fake minutes).
    private async Task<T> RunAsync<T>(Task<T> task)
    {
        for (var i = 0; i < 2400 && !task.IsCompleted; i++)
        {
            await Task.Delay(1, CancellationToken.None);
            _time.Advance(Step);
        }
        return await task;
    }

    private TimeSpan Gap(int index) => _requestTimes[index] - _requestTimes[index - 1];

    [TestMethod]
    public async Task Status429_WaitsForRetryAfterSeconds()
    {
        using var client = CreateClient();
        Respond(HttpStatusCode.TooManyRequests, configure: r => r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(30)));
        Respond(HttpStatusCode.OK, """{"expenses":[]}""");

        var response = await RunAsync(GetAsync(client));

        Assert.IsNotNull(response.Expenses);
        Assert.HasCount(2, _requestTimes);
        Assert.IsTrue(Gap(1) >= TimeSpan.FromSeconds(30) && Gap(1) <= TimeSpan.FromSeconds(31), $"Waited {Gap(1)}");
    }

    [TestMethod]
    public async Task Status429_WaitsUntilRetryAfterDate()
    {
        using var client = CreateClient();
        var retryAt = _time.GetUtcNow().AddSeconds(20);
        Respond(HttpStatusCode.TooManyRequests, configure: r => r.Headers.RetryAfter = new RetryConditionHeaderValue(retryAt));
        Respond(HttpStatusCode.OK, """{"expenses":[]}""");

        await RunAsync(GetAsync(client));

        Assert.HasCount(2, _requestTimes);
        Assert.IsTrue(_requestTimes[1] >= retryAt && _requestTimes[1] <= retryAt.AddSeconds(1), $"Retried at {_requestTimes[1]}, expected {retryAt}");
    }

    [TestMethod]
    public async Task Status503_WithoutRetryAfter_BacksOffExponentially()
    {
        using var client = CreateClient(maxRetries: 2);
        Respond(HttpStatusCode.ServiceUnavailable);
        Respond(HttpStatusCode.ServiceUnavailable);
        Respond(HttpStatusCode.OK, """{"expenses":[]}""");

        await RunAsync(GetAsync(client));

        Assert.HasCount(3, _requestTimes);
        Assert.IsTrue(Gap(1) >= TimeSpan.FromSeconds(0.8) && Gap(1) <= TimeSpan.FromSeconds(1.5), $"First wait {Gap(1)}");
        Assert.IsTrue(Gap(2) >= TimeSpan.FromSeconds(1.6) && Gap(2) <= TimeSpan.FromSeconds(2.7), $"Second wait {Gap(2)}");
    }

    [TestMethod]
    public async Task NetworkError_IsRetried()
    {
        using var client = CreateClient();
        RespondNetworkError();
        Respond(HttpStatusCode.OK, """{"expenses":[]}""");

        var response = await RunAsync(GetAsync(client));

        Assert.IsNotNull(response.Expenses);
        Assert.HasCount(2, _requestTimes);
    }

    [TestMethod]
    public async Task NetworkError_OnTheLastAttempt_IsThrown()
    {
        using var client = CreateClient(maxRetries: 1);
        RespondNetworkError();
        RespondNetworkError();

        var exception = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => RunAsync(GetAsync(client)));

        Assert.AreEqual("Connection reset", exception.Message);
        Assert.HasCount(2, _requestTimes);
    }

    [TestMethod]
    public async Task GivesUpAfterMaxRetries_AndThrowsTheLastError()
    {
        using var client = CreateClient(maxRetries: 2);
        Respond(HttpStatusCode.ServiceUnavailable);
        Respond(HttpStatusCode.ServiceUnavailable);
        Respond(HttpStatusCode.ServiceUnavailable, """{"errors":{"base":["Down for maintenance"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => RunAsync(GetAsync(client)));

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
        Assert.AreEqual("Down for maintenance", Assert.ContainsSingle(exception.Errors));
        Assert.HasCount(3, _requestTimes);
    }

    [TestMethod]
    public async Task Status429_AfterMaxRetries_ThrowsRateLimitException()
    {
        using var client = CreateClient(maxRetries: 1);
        Respond(HttpStatusCode.TooManyRequests, configure: r => r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(5)));
        Respond(HttpStatusCode.TooManyRequests, configure: r => r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(7)));

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseRateLimitException>(() => RunAsync(GetAsync(client)));

        Assert.AreEqual(TimeSpan.FromSeconds(7), exception.RetryAfter);
        Assert.HasCount(2, _requestTimes);
    }

    [TestMethod]
    public async Task RetryAfterLongerThanTimeout_IsNotWaitedFor()
    {
        using var client = CreateClient(timeout: TimeSpan.FromSeconds(100));
        Respond(HttpStatusCode.TooManyRequests, configure: r => r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(10)));

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseRateLimitException>(() => GetAsync(client));

        Assert.AreEqual(TimeSpan.FromMinutes(10), exception.RetryAfter);
        Assert.HasCount(1, _requestTimes);
    }

    [TestMethod]
    public async Task Post_IsNeverRetried()
    {
        using var client = CreateClient(maxRetries: 2);
        Respond(HttpStatusCode.ServiceUnavailable);

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => PostAsync(client));

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
        Assert.HasCount(1, _requestTimes);
    }

    [TestMethod]
    public async Task Post_NetworkError_IsNotRetried()
    {
        using var client = CreateClient(maxRetries: 2);
        RespondNetworkError();

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => PostAsync(client));

        Assert.HasCount(1, _requestTimes);
    }

    [TestMethod]
    [DataRow(HttpStatusCode.BadRequest)]
    [DataRow(HttpStatusCode.InternalServerError)]
    [DataRow(HttpStatusCode.BadGateway)]
    public async Task OtherErrors_AreNotRetried(HttpStatusCode status)
    {
        using var client = CreateClient();
        Respond(status);

        await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => GetAsync(client));

        Assert.HasCount(1, _requestTimes);
    }

    [TestMethod]
    public async Task MaxRetriesZero_DisablesRetries()
    {
        using var client = CreateClient(maxRetries: 0);
        Respond(HttpStatusCode.ServiceUnavailable);

        await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => GetAsync(client));

        Assert.HasCount(1, _requestTimes);
    }

    [TestMethod]
    public async Task Cancellation_DuringTheWait_StopsRetrying()
    {
        using var client = CreateClient();
        using var cancellation = new CancellationTokenSource();
        Respond(HttpStatusCode.TooManyRequests, configure: r => r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(60)));

        var task = GetAsync(client, cancellation.Token);
        _time.Advance(TimeSpan.FromSeconds(10));
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => task);
        Assert.HasCount(1, _requestTimes);
    }

    [TestMethod]
    public async Task Timeout_IsNotRetried()
    {
        using var client = CreateClient(timeout: TimeSpan.FromSeconds(5));
        _handler.Respond(async (_, cancellationToken) =>
        {
            _requestTimes.Add(_time.GetUtcNow());
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var exception = await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => RunAsync(GetAsync(client)));

        Assert.IsInstanceOfType<TimeoutException>(exception.InnerException);
        Assert.HasCount(1, _requestTimes);
    }

    [TestMethod]
    public async Task EveryAttempt_SendsAFreshRequestWithAuthentication()
    {
        using var client = CreateClient();
        Respond(HttpStatusCode.ServiceUnavailable);
        Respond(HttpStatusCode.OK, """{"expenses":[]}""");

        await RunAsync(GetAsync(client));

        Assert.HasCount(2, _handler.Requests);
        Assert.IsTrue(_handler.Requests.All(r => r.Header("Authorization") == "Bearer key"));
        Assert.IsTrue(_handler.Requests.All(r => r.Uri == new Uri("https://secure.splitwise.com/api/v3.0/get_expenses")));
    }
}
