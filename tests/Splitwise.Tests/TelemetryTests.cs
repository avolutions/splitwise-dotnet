using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Time.Testing;
using Splitwise.Models;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class TelemetryTests : IDisposable
{
    private const string SecretKey = "secret-api-key-123";

    private readonly FakeHttpMessageHandler _handler = new();
    private readonly FakeTimeProvider _time = new();
    private readonly SplitwiseClient _client;
    private readonly ActivityListener _activityListener;
    private readonly MeterListener _meterListener = new();
    private readonly List<Activity> _activities = [];
    private readonly List<(string Instrument, double Value, Dictionary<string, object?> Tags)> _measurements = [];

    public TelemetryTests()
    {
        _client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = SecretKey, MaxRetries = 2, TimeProvider = _time }, _handler);

        _activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Splitwise",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _activities.Add,
        };
        ActivitySource.AddActivityListener(_activityListener);

        _meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == "Splitwise")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _meterListener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags));
        _meterListener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags));
        _meterListener.Start();
    }

    public void Dispose()
    {
        _activityListener.Dispose();
        _meterListener.Dispose();
        _client.Dispose();
        _handler.Dispose();
    }

    private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var copy = new Dictionary<string, object?>();
        foreach (var tag in tags)
        {
            copy[tag.Key] = tag.Value;
        }
        _measurements.Add((instrument.Name, value, copy));
    }

    private (string Instrument, double Value, Dictionary<string, object?> Tags) SingleDuration() =>
        Assert.ContainsSingle(_measurements.Where(m => m.Instrument == "splitwise.client.operation.duration"));

    // Advances the fake clock until the task completes, so retry waits pass without real waiting.
    private async Task RunAsync(Task task)
    {
        for (var i = 0; i < 1000 && !task.IsCompleted; i++)
        {
            await Task.Delay(1, CancellationToken.None);
            _time.Advance(TimeSpan.FromMilliseconds(250));
        }
        await task;
    }

    [TestMethod]
    public async Task SuccessfulCall_RecordsActivityAndDuration()
    {
        _handler.RespondJson("""{"expense":{"id":51023}}""");

        await _client.Expenses.GetAsync(51023);

        var activity = Assert.ContainsSingle(_activities);
        Assert.AreEqual("GET /get_expense/{id}", activity.DisplayName);
        Assert.AreEqual(ActivityKind.Client, activity.Kind);
        Assert.AreEqual("GET", activity.GetTagItem("http.request.method"));
        Assert.AreEqual("/get_expense/{id}", activity.GetTagItem("url.template"));
        Assert.AreEqual(200, activity.GetTagItem("http.response.status_code"));
        Assert.AreEqual(0, activity.GetTagItem("splitwise.retry_count"));
        Assert.AreEqual(ActivityStatusCode.Unset, activity.Status);
        Assert.IsNull(activity.GetTagItem("error.type"));

        var duration = SingleDuration();
        Assert.AreEqual("GET", duration.Tags["http.request.method"]);
        Assert.AreEqual("/get_expense/{id}", duration.Tags["url.template"]);
        Assert.AreEqual(200, duration.Tags["http.response.status_code"]);
        Assert.IsFalse(duration.Tags.ContainsKey("error.type"));
    }

    [TestMethod]
    public async Task Retries_AreCountedAndAddedAsEvents()
    {
        _handler.Respond(HttpStatusCode.TooManyRequests, configure: r => r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(3)));
        _handler.Respond((_, _) => throw new HttpRequestException("Connection reset"));
        _handler.RespondJson("""{"expenses":[]}""");

        await RunAsync(_client.Expenses.ListAsync());

        var activity = Assert.ContainsSingle(_activities);
        Assert.AreEqual(2, activity.GetTagItem("splitwise.retry_count"));
        var events = activity.Events.Where(e => e.Name == "splitwise.retry").ToList();
        Assert.HasCount(2, events);
        Assert.AreEqual("429", events[0].Tags.Single(t => t.Key == "splitwise.retry.reason").Value);
        Assert.AreEqual(3.0, events[0].Tags.Single(t => t.Key == "splitwise.retry.delay").Value);
        Assert.AreEqual("network_error", events[1].Tags.Single(t => t.Key == "splitwise.retry.reason").Value);

        var retries = _measurements.Where(m => m.Instrument == "splitwise.client.retries").ToList();
        Assert.HasCount(2, retries);
        Assert.AreEqual("429", retries[0].Tags["splitwise.retry.reason"]);
        Assert.AreEqual("network_error", retries[1].Tags["splitwise.retry.reason"]);
        Assert.IsTrue(retries.All(r => (string?)r.Tags["url.template"] == "/get_expenses"));

        Assert.IsTrue(SingleDuration().Value >= 3.0, "The duration includes the wait before the retry.");
    }

    [TestMethod]
    public async Task FailedCall_RecordsStatusAndErrorTypeButNoMessage()
    {
        _handler.Respond(HttpStatusCode.NotFound, """{"errors":{"base":["Ada Lovelace (ada@example.com) not found"]}}""");

        await Assert.ThrowsExactlyAsync<SplitwiseNotFoundException>(() => _client.Users.GetAsync(42));

        var activity = Assert.ContainsSingle(_activities);
        Assert.AreEqual(404, activity.GetTagItem("http.response.status_code"));
        Assert.AreEqual("Splitwise.SplitwiseNotFoundException", activity.GetTagItem("error.type"));
        Assert.AreEqual(ActivityStatusCode.Error, activity.Status);
        Assert.AreEqual("Splitwise.SplitwiseNotFoundException", activity.StatusDescription);

        var duration = SingleDuration();
        Assert.AreEqual(404, duration.Tags["http.response.status_code"]);
        Assert.AreEqual("Splitwise.SplitwiseNotFoundException", duration.Tags["error.type"]);
    }

    [TestMethod]
    public async Task ErrorsInA200Response_RecordStatus200WithErrorType()
    {
        _handler.RespondJson("""{"success":false}""");

        await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Groups.DeleteAsync(5));

        var activity = Assert.ContainsSingle(_activities);
        Assert.AreEqual("POST /delete_group/{id}", activity.DisplayName);
        Assert.AreEqual(200, activity.GetTagItem("http.response.status_code"));
        Assert.AreEqual("Splitwise.SplitwiseApiException", activity.GetTagItem("error.type"));
    }

    [TestMethod]
    public async Task NetworkError_RecordsErrorTypeWithoutStatus()
    {
        _handler.Respond((_, _) => throw new HttpRequestException("No route to host"));

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => _client.Comments.CreateAsync(1, "Hi"));

        var activity = Assert.ContainsSingle(_activities);
        Assert.AreEqual("System.Net.Http.HttpRequestException", activity.GetTagItem("error.type"));
        Assert.IsNull(activity.GetTagItem("http.response.status_code"));
        Assert.IsFalse(SingleDuration().Tags.ContainsKey("http.response.status_code"));
    }

    [TestMethod]
    public async Task NothingSensitive_IsRecorded()
    {
        _handler.RespondJson("""{"expenses":[{"id":1,"cost":"1.00","description":"Private dinner"}],"errors":{}}""");

        await _client.Expenses.CreateAsync(ExpenseRequest.SplitEqually(98765, 1m, "Private dinner"));
        _handler.RespondJson("""{"expenses":[]}""");
        await _client.Expenses.ListAsync(new ExpenseQuery { GroupId = 98765 });

        var recorded = _activities
            .SelectMany(a => a.TagObjects.Select(t => $"{t.Key}={t.Value}").Append(a.DisplayName).Append(a.StatusDescription ?? ""))
            .Concat(_measurements.SelectMany(m => m.Tags.Select(t => $"{t.Key}={t.Value}")))
            .ToList();
        Assert.IsFalse(recorded.Any(text => text.Contains(SecretKey, StringComparison.Ordinal)), "The API key was recorded.");
        Assert.IsFalse(recorded.Any(text => text.Contains("Private dinner", StringComparison.Ordinal)), "A body was recorded.");
        Assert.IsFalse(recorded.Any(text => text.Contains("98765", StringComparison.Ordinal)), "An ID or query value was recorded.");
    }

    [TestMethod]
    public async Task HttpRequests_AreChildrenOfTheOperation()
    {
        Activity? current = null;
        _handler.Respond((_, _) =>
        {
            current = Activity.Current;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"currencies":[]}""") });
        });

        await _client.Other.GetCurrenciesAsync();

        Assert.AreSame(Assert.ContainsSingle(_activities), current, "The handler runs inside the operation's activity.");
    }

    [TestMethod]
    public async Task WithoutListeners_NothingFails()
    {
        _activityListener.Dispose();
        _meterListener.Dispose();
        _handler.RespondJson("""{"currencies":[]}""");

        await _client.Other.GetCurrenciesAsync();

        Assert.IsEmpty(_activities);
    }
}
