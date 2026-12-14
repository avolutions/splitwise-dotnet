using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Splitwise.Generated;
using Splitwise.Internal.Json;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class ResponseHandlingTests : IDisposable
{
    // MSTest creates a new instance for every test, so each test gets its own handler and client.
    private readonly FakeHttpMessageHandler _handler;
    private readonly SplitwiseClient _client;

    public ResponseHandlingTests()
    {
        _handler = new FakeHttpMessageHandler();
        // No retries here: these tests are about mapping a single response. RetryTests cover retries.
        _client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key", MaxRetries = 0 }, _handler);
    }

    public void Dispose()
    {
        _client.Dispose();
        _handler.Dispose();
    }

    private Task<GetExpensesResponse> GetExpensesAsync() =>
        _client.Transport.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, new Uri("get_expenses", UriKind.Relative)),
            SplitwiseJsonContext.Default.GetExpensesResponse,
            CancellationToken.None);

    private Task<DeleteGroupResponse> DeleteGroupAsync() =>
        _client.Transport.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, new Uri("delete_group/1", UriKind.Relative)),
            SplitwiseJsonContext.Default.DeleteGroupResponse,
            CancellationToken.None);

    [TestMethod]
    public async Task Success_ReturnsTheDto()
    {
        _handler.RespondJson("""{"expenses":[{"id":7,"cost":"10.00"}]}""");

        var response = await GetExpensesAsync();

        Assert.AreEqual(7L, Assert.ContainsSingle(response.Expenses!).Id);
    }

    [TestMethod]
    public async Task Success_WithEmptyErrorsAndSuccessTrue_ReturnsTheDto()
    {
        _handler.RespondJson("""{"success":true,"errors":{}}""");

        var response = await DeleteGroupAsync();

        Assert.IsTrue(response.Success);
    }

    [TestMethod]
    public async Task Status400_ThrowsApiExceptionWithBaseErrors()
    {
        const string body = """{"errors":{"base":["Unrecognized parameter `bad_parameter`"]}}""";
        _handler.Respond(HttpStatusCode.BadRequest, body);

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(GetExpensesAsync);

        Assert.AreEqual(HttpStatusCode.BadRequest, exception.StatusCode);
        Assert.AreEqual("Unrecognized parameter `bad_parameter`", Assert.ContainsSingle(exception.Errors));
        Assert.IsEmpty(exception.FieldErrors);
        Assert.AreEqual(body, exception.RawResponse);
        StringAssert.Contains(exception.Message, "Unrecognized parameter");
    }

    [TestMethod]
    public async Task Status401_ThrowsAuthenticationExceptionWithErrorMessage()
    {
        _handler.Respond(HttpStatusCode.Unauthorized, """{"error":"Invalid API request: you are not logged in"}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseAuthenticationException>(GetExpensesAsync);

        Assert.AreEqual(HttpStatusCode.Unauthorized, exception.StatusCode);
        Assert.AreEqual("Invalid API request: you are not logged in", Assert.ContainsSingle(exception.Errors));
    }

    [TestMethod]
    public async Task Status403_ThrowsForbiddenException()
    {
        _handler.Respond(HttpStatusCode.Forbidden, """{"errors":{"base":["Invalid API request: you do not have permission to perform that action"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseForbiddenException>(GetExpensesAsync);

        Assert.AreEqual(HttpStatusCode.Forbidden, exception.StatusCode);
        Assert.ContainsSingle(exception.Errors);
    }

    [TestMethod]
    public async Task Status404_ThrowsNotFoundException()
    {
        _handler.Respond(HttpStatusCode.NotFound, """{"errors":{"base":["Invalid API Request: record not found"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseNotFoundException>(GetExpensesAsync);

        Assert.AreEqual("Invalid API Request: record not found", Assert.ContainsSingle(exception.Errors));
    }

    [TestMethod]
    public async Task Status429_ThrowsRateLimitExceptionWithRetryAfterSeconds()
    {
        _handler.Respond(HttpStatusCode.TooManyRequests, configure: r => r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(30)));

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseRateLimitException>(GetExpensesAsync);

        Assert.AreEqual(TimeSpan.FromSeconds(30), exception.RetryAfter);
        Assert.IsEmpty(exception.Errors);
    }

    [TestMethod]
    public async Task Status429_WithRetryAfterDate_UsesTheTimeUntilThatDate()
    {
        var retryAt = DateTimeOffset.UtcNow.AddMinutes(2);
        _handler.Respond(HttpStatusCode.TooManyRequests, configure: r => r.Headers.RetryAfter = new RetryConditionHeaderValue(retryAt));

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseRateLimitException>(GetExpensesAsync);

        Assert.IsTrue(exception.RetryAfter > TimeSpan.FromSeconds(100) && exception.RetryAfter <= TimeSpan.FromMinutes(2), $"RetryAfter was {exception.RetryAfter}");
    }

    [TestMethod]
    public async Task Status429_WithoutRetryAfter_HasNoRetryAfter()
    {
        _handler.Respond(HttpStatusCode.TooManyRequests);

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseRateLimitException>(GetExpensesAsync);

        Assert.IsNull(exception.RetryAfter);
    }

    [TestMethod]
    public async Task Status500_WithHtmlBody_KeepsTheRawResponse()
    {
        const string html = "<html><body>Internal Server Error</body></html>";
        _handler.Respond(HttpStatusCode.InternalServerError, configure: r => r.Content = new StringContent(html));

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(GetExpensesAsync);

        Assert.AreEqual(HttpStatusCode.InternalServerError, exception.StatusCode);
        Assert.IsEmpty(exception.Errors);
        Assert.AreEqual(html, exception.RawResponse);
        StringAssert.Contains(exception.Message, "500");
    }

    [TestMethod]
    public async Task Status200_WithBaseErrors_Throws()
    {
        _handler.RespondJson("""{"expenses":[],"errors":{"base":["You cannot add unknown users to a group by user_id"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(GetExpensesAsync);

        Assert.AreEqual(HttpStatusCode.OK, exception.StatusCode);
        Assert.AreEqual("You cannot add unknown users to a group by user_id", Assert.ContainsSingle(exception.Errors));
    }

    [TestMethod]
    public async Task Status200_WithFieldErrors_FillsErrorsAndFieldErrors()
    {
        _handler.RespondJson("""{"errors":{"base":["Invalid expense"],"cost":["must be positive","is required"],"currency_code":"is unknown"}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(GetExpensesAsync);

        CollectionAssert.AreEqual(
            new List<string> { "Invalid expense", "cost: must be positive", "cost: is required", "currency_code: is unknown" },
            exception.Errors.ToList());
        CollectionAssert.AreEqual(new List<string> { "must be positive", "is required" }, exception.FieldErrors["cost"].ToList());
        Assert.AreEqual("is unknown", Assert.ContainsSingle(exception.FieldErrors["currency_code"]));
        Assert.IsFalse(exception.FieldErrors.ContainsKey("base"));
    }

    [TestMethod]
    public async Task Status200_WithErrorArray_Throws()
    {
        _handler.RespondJson("""{"success":false,"errors":["Group could not be restored"]}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(DeleteGroupAsync);

        Assert.AreEqual("Group could not be restored", Assert.ContainsSingle(exception.Errors));
    }

    [TestMethod]
    public async Task Status200_WithSuccessFalse_Throws()
    {
        _handler.RespondJson("""{"success":false}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(DeleteGroupAsync);

        Assert.AreEqual(HttpStatusCode.OK, exception.StatusCode);
        Assert.IsEmpty(exception.Errors);
        StringAssert.Contains(exception.Message, "did not succeed");
    }

    [TestMethod]
    public async Task Status200_WithMalformedJson_Throws()
    {
        _handler.RespondJson("""{"expenses":[""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(GetExpensesAsync);

        Assert.AreEqual(HttpStatusCode.OK, exception.StatusCode);
        Assert.IsInstanceOfType<JsonException>(exception.InnerException);
        Assert.AreEqual("""{"expenses":[""", exception.RawResponse);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public async Task Status200_WithEmptyBody_Throws(string body)
    {
        _handler.Respond(HttpStatusCode.OK, configure: r => r.Content = new StringContent(body));

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(GetExpensesAsync);

        StringAssert.Contains(exception.Message, "empty body");
    }

    [TestMethod]
    public async Task Status200_WithNullBody_Throws()
    {
        _handler.RespondJson("null");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(GetExpensesAsync);

        StringAssert.Contains(exception.Message, "null body");
    }

    [TestMethod]
    public async Task Status200_WithWrongShape_Throws()
    {
        _handler.RespondJson("""{"expenses":5}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(GetExpensesAsync);

        Assert.IsInstanceOfType<JsonException>(exception.InnerException);
        StringAssert.Contains(exception.Message, nameof(GetExpensesResponse));
    }

    [TestMethod]
    public async Task ErrorResponse_WithoutBody_StillThrows()
    {
        _handler.Respond(HttpStatusCode.BadGateway);

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(GetExpensesAsync);

        Assert.AreEqual(HttpStatusCode.BadGateway, exception.StatusCode);
        Assert.IsEmpty(exception.Errors);
    }
}
