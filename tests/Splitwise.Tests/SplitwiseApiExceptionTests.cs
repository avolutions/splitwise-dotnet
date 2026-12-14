using System.Net;

namespace Splitwise.Tests;

[TestClass]
public sealed class SplitwiseApiExceptionTests
{
    [TestMethod]
    public void Constructor_SetsAllProperties()
    {
        var inner = new InvalidOperationException("inner");
        var fieldErrors = new Dictionary<string, string[]> { ["cost"] = ["must be positive"] };

        var exception = new SplitwiseApiException(
            "Request failed",
            HttpStatusCode.BadRequest,
            ["cost: must be positive"],
            fieldErrors,
            """{"errors":{"cost":["must be positive"]}}""",
            inner);

        Assert.AreEqual("Request failed", exception.Message);
        Assert.AreEqual(HttpStatusCode.BadRequest, exception.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, ((HttpRequestException)exception).StatusCode);
        Assert.AreEqual("cost: must be positive", Assert.ContainsSingle(exception.Errors));
        Assert.AreSame(fieldErrors, exception.FieldErrors);
        Assert.AreEqual("""{"errors":{"cost":["must be positive"]}}""", exception.RawResponse);
        Assert.AreSame(inner, exception.InnerException);
    }

    [TestMethod]
    public void Constructor_WithoutDetails_UsesEmptyCollections()
    {
        var exception = new SplitwiseApiException("Request failed", HttpStatusCode.OK);

        Assert.AreEqual(HttpStatusCode.OK, exception.StatusCode);
        Assert.IsEmpty(exception.Errors);
        Assert.IsEmpty(exception.FieldErrors);
        Assert.IsNull(exception.RawResponse);
        Assert.IsNull(exception.InnerException);
    }

    [TestMethod]
    public void Constructor_TruncatesLongRawResponse()
    {
        var body = new string('x', SplitwiseApiException.MaxRawResponseLength + 100);

        var exception = new SplitwiseApiException("Request failed", HttpStatusCode.InternalServerError, rawResponse: body);

        Assert.AreEqual(SplitwiseApiException.MaxRawResponseLength, exception.RawResponse!.Length);
    }

    [TestMethod]
    public void Constructor_KeepsRawResponseAtTheLimit()
    {
        var body = new string('x', SplitwiseApiException.MaxRawResponseLength);

        var exception = new SplitwiseApiException("Request failed", HttpStatusCode.InternalServerError, rawResponse: body);

        Assert.AreEqual(body, exception.RawResponse);
    }

    [TestMethod]
    public void Subclasses_HaveTheirStatusCode()
    {
        string[] errors = ["error"];

        AssertApiException(new SplitwiseAuthenticationException("m", errors, "raw"), HttpStatusCode.Unauthorized);
        AssertApiException(new SplitwiseForbiddenException("m", errors, "raw"), HttpStatusCode.Forbidden);
        AssertApiException(new SplitwiseNotFoundException("m", errors, "raw"), HttpStatusCode.NotFound);
        AssertApiException(new SplitwiseRateLimitException("m", TimeSpan.FromSeconds(3), errors, "raw"), HttpStatusCode.TooManyRequests);

        static void AssertApiException(SplitwiseApiException exception, HttpStatusCode expected)
        {
            Assert.AreEqual(expected, exception.StatusCode);
            Assert.AreEqual("m", exception.Message);
            Assert.AreEqual("error", Assert.ContainsSingle(exception.Errors));
            Assert.AreEqual("raw", exception.RawResponse);
        }
    }

    [TestMethod]
    public void RateLimitException_ExposesRetryAfter()
    {
        Assert.AreEqual(TimeSpan.FromSeconds(30), new SplitwiseRateLimitException("m", TimeSpan.FromSeconds(30)).RetryAfter);
        Assert.IsNull(new SplitwiseRateLimitException("m").RetryAfter);
    }
}
