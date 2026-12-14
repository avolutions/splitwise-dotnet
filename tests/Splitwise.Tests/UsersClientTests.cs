using System.Net;
using System.Text.Json;
using Splitwise.Models;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class UsersClientTests : IDisposable
{
    private const string UserJson = """
        {
          "id": 9007199254740993,
          "first_name": "Ada",
          "last_name": "Lovelace",
          "email": "ada@example.com",
          "registration_status": "confirmed",
          "picture": { "small": "https://example.com/s.png", "medium": "https://example.com/m.png", "large": "not a url" },
          "custom_picture": true
        }
        """;

    private readonly FakeHttpMessageHandler _handler = new();
    private readonly SplitwiseClient _client;

    public UsersClientTests() =>
        _client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key", MaxRetries = 0 }, _handler);

    public void Dispose()
    {
        _client.Dispose();
        _handler.Dispose();
    }

    [TestMethod]
    public async Task GetCurrentAsync_SendsGetAndMapsTheCurrentUser()
    {
        _handler.RespondJson("""
            {"user":{"id":1,"first_name":"Ada","last_name":null,"registration_status":"confirmed",
              "notifications_read":"2017-06-02T20:21:57Z","notifications_count":12,
              "notifications":{"added_as_friend":true,"bills":false},"default_currency":"EUR","locale":"en"}}
            """);

        var user = await _client.Users.GetCurrentAsync();

        var request = Assert.ContainsSingle(_handler.Requests);
        Assert.AreEqual(HttpMethod.Get, request.Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_current_user", request.Uri.AbsoluteUri);
        Assert.AreEqual(1L, user.Id);
        Assert.IsNull(user.LastName);
        Assert.AreEqual(new DateTimeOffset(2017, 6, 2, 20, 21, 57, TimeSpan.Zero), user.NotificationsRead);
        Assert.AreEqual(12, user.NotificationsCount);
        Assert.IsTrue(user.NotificationSettings["added_as_friend"]);
        Assert.IsFalse(user.NotificationSettings["bills"]);
        Assert.AreEqual("EUR", user.DefaultCurrency);
        Assert.AreEqual("en", user.Locale);
    }

    [TestMethod]
    public async Task GetCurrentAsync_WithOnlyTheId_UsesDefaults()
    {
        _handler.RespondJson("""{"user":{"id":1}}""");

        var user = await _client.Users.GetCurrentAsync();

        Assert.AreEqual("", user.FirstName);
        Assert.AreEqual(RegistrationStatus.Unknown, user.RegistrationStatus);
        Assert.IsNull(user.NotificationsRead);
        Assert.AreEqual(0, user.NotificationsCount);
        Assert.IsEmpty(user.NotificationSettings);
        Assert.IsNull(user.Picture);
    }

    [TestMethod]
    public async Task GetAsync_SendsTheIdAndMapsTheUser()
    {
        _handler.RespondJson($$"""{"user":{{UserJson}}}""");

        var user = await _client.Users.GetAsync(9007199254740993);

        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_user/9007199254740993", Assert.ContainsSingle(_handler.Requests).Uri.AbsoluteUri);
        Assert.AreEqual(9007199254740993L, user.Id);
        Assert.AreEqual("Ada", user.FirstName);
        Assert.AreEqual("Lovelace", user.LastName);
        Assert.AreEqual("ada@example.com", user.Email);
        Assert.AreEqual(RegistrationStatus.Confirmed, user.RegistrationStatus);
        Assert.IsTrue(user.CustomPicture);
        Assert.AreEqual(new Uri("https://example.com/s.png"), user.Picture!.Small);
        Assert.AreEqual(new Uri("https://example.com/m.png"), user.Picture.Medium);
        Assert.IsNull(user.Picture.Large);
    }

    [TestMethod]
    [DataRow("confirmed", RegistrationStatus.Confirmed)]
    [DataRow("dummy", RegistrationStatus.Dummy)]
    [DataRow("invited", RegistrationStatus.Invited)]
    [DataRow("something_new", RegistrationStatus.Unknown)]
    public async Task GetAsync_MapsRegistrationStatus(string value, RegistrationStatus expected)
    {
        _handler.RespondJson($$$"""{"user":{"id":1,"registration_status":"{{{value}}}"}}""");

        var user = await _client.Users.GetAsync(1);

        Assert.AreEqual(expected, user.RegistrationStatus);
    }

    [TestMethod]
    public async Task GetAsync_NotFound_ThrowsNotFoundException()
    {
        _handler.Respond(HttpStatusCode.NotFound, """{"errors":{"base":["Invalid API Request: record not found"]}}""");

        await Assert.ThrowsExactlyAsync<SplitwiseNotFoundException>(() => _client.Users.GetAsync(5));
    }

    [TestMethod]
    public async Task GetAsync_WithoutUser_Throws()
    {
        _handler.RespondJson("{}");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Users.GetAsync(5));

        StringAssert.Contains(exception.Message, "'user'");
    }

    [TestMethod]
    public async Task GetAsync_UserWithoutId_Throws()
    {
        _handler.RespondJson("""{"user":{"first_name":"Ada"}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Users.GetAsync(5));

        StringAssert.Contains(exception.Message, "'id'");
    }

    [TestMethod]
    public async Task UpdateAsync_PostsOnlyTheSetFieldsAsJson()
    {
        _handler.RespondJson("""{"user":""" + UserJson + ""","errors":[]}""");

        var user = await _client.Users.UpdateAsync(42, new UpdateUserRequest { FirstName = "Ada", DefaultCurrency = "EUR" });

        var request = Assert.ContainsSingle(_handler.Requests);
        Assert.AreEqual(HttpMethod.Post, request.Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/update_user/42", request.Uri.AbsoluteUri);
        StringAssert.StartsWith(request.Header("Content-Type"), "application/json");
        using var body = JsonDocument.Parse(request.Body!);
        CollectionAssert.AreEquivalent(
            new List<string> { "first_name", "default_currency" },
            body.RootElement.EnumerateObject().Select(p => p.Name).ToList());
        Assert.AreEqual("Ada", body.RootElement.GetProperty("first_name").GetString());
        Assert.AreEqual("EUR", body.RootElement.GetProperty("default_currency").GetString());
        Assert.AreEqual("Ada", user.FirstName);
    }

    [TestMethod]
    public async Task UpdateAsync_WithFieldErrors_Throws()
    {
        _handler.RespondJson("""{"errors":{"email":["is invalid"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(
            () => _client.Users.UpdateAsync(42, new UpdateUserRequest { Email = "nope" }));

        Assert.AreEqual("is invalid", Assert.ContainsSingle(exception.FieldErrors["email"]));
    }

    [TestMethod]
    public async Task UpdateAsync_NullRequest_Throws()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => _client.Users.UpdateAsync(42, null!));

        Assert.IsEmpty(_handler.Requests);
    }
}
