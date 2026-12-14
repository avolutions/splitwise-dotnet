using System.Net;
using System.Text.Json;
using Splitwise.Models;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class FriendsClientTests : IDisposable
{
    private const string FriendJson = """
        {
          "id": 90261,
          "first_name": "Grace",
          "last_name": "Hopper",
          "email": "grace@example.com",
          "registration_status": "confirmed",
          "picture": { "medium": "https://example.com/m.png" },
          "groups": [
            { "group_id": 571, "balance": [ { "currency_code": "USD", "amount": "414.5" } ] },
            { "group_id": 0, "balance": [] }
          ],
          "balance": [ { "currency_code": "USD", "amount": "414.5" }, { "currency_code": "EUR", "amount": "-2.25" } ],
          "updated_at": "2019-08-24T14:15:22Z"
        }
        """;

    private readonly FakeHttpMessageHandler _handler = new();
    private readonly SplitwiseClient _client;

    public FriendsClientTests() =>
        _client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key", MaxRetries = 0 }, _handler);

    public void Dispose()
    {
        _client.Dispose();
        _handler.Dispose();
    }

    private RecordedRequest SingleRequest() => Assert.ContainsSingle(_handler.Requests);

    private static Dictionary<string, JsonElement> BodyOf(RecordedRequest request)
    {
        using var document = JsonDocument.Parse(request.Body!);
        return document.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
    }

    [TestMethod]
    public async Task ListAsync_MapsAllFriends()
    {
        _handler.RespondJson($$"""{"friends":[{{FriendJson}},{"id":7,"first_name":"Alan"}]}""");

        var friends = await _client.Friends.ListAsync();

        Assert.AreEqual(HttpMethod.Get, SingleRequest().Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_friends", SingleRequest().Uri.AbsoluteUri);
        Assert.HasCount(2, friends);
        Assert.AreEqual(90261L, friends[0].Id);
        Assert.AreEqual(7L, friends[1].Id);
    }

    [TestMethod]
    public async Task ListAsync_WithoutFriends_ReturnsAnEmptyList()
    {
        _handler.RespondJson("{}");

        Assert.IsEmpty(await _client.Friends.ListAsync());
    }

    [TestMethod]
    public async Task GetAsync_MapsEveryField()
    {
        _handler.RespondJson($$"""{"friend":{{FriendJson}}}""");

        var friend = await _client.Friends.GetAsync(90261);

        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_friend/90261", SingleRequest().Uri.AbsoluteUri);
        Assert.AreEqual("Grace", friend.FirstName);
        Assert.AreEqual("Hopper", friend.LastName);
        Assert.AreEqual("grace@example.com", friend.Email);
        Assert.AreEqual(RegistrationStatus.Confirmed, friend.RegistrationStatus);
        Assert.AreEqual(new Uri("https://example.com/m.png"), friend.Picture!.Medium);
        Assert.AreEqual(new DateTimeOffset(2019, 8, 24, 14, 15, 22, TimeSpan.Zero), friend.UpdatedAt);

        Assert.HasCount(2, friend.Balance);
        Assert.AreEqual(new Balance { CurrencyCode = "USD", Amount = 414.5m }, friend.Balance[0]);
        Assert.AreEqual(new Balance { CurrencyCode = "EUR", Amount = -2.25m }, friend.Balance[1]);

        Assert.HasCount(2, friend.Groups);
        Assert.AreEqual(571L, friend.Groups[0].GroupId);
        Assert.AreEqual(414.5m, Assert.ContainsSingle(friend.Groups[0].Balance).Amount);
        Assert.AreEqual(0L, friend.Groups[1].GroupId);
        Assert.IsEmpty(friend.Groups[1].Balance);
    }

    [TestMethod]
    public async Task GetAsync_WithOnlyTheId_UsesDefaults()
    {
        _handler.RespondJson("""{"friend":{"id":3}}""");

        var friend = await _client.Friends.GetAsync(3);

        Assert.IsEmpty(friend.Balance);
        Assert.IsEmpty(friend.Groups);
        Assert.IsNull(friend.UpdatedAt);
    }

    [TestMethod]
    public async Task GetAsync_NotFound_ThrowsNotFoundException()
    {
        _handler.Respond(HttpStatusCode.NotFound, """{"errors":{"base":["Invalid API Request: record not found"]}}""");

        await Assert.ThrowsExactlyAsync<SplitwiseNotFoundException>(() => _client.Friends.GetAsync(3));
    }

    [TestMethod]
    public async Task GetAsync_WithInvalidAmount_Throws()
    {
        _handler.RespondJson("""{"friend":{"id":3,"balance":[{"currency_code":"USD","amount":"1,5"}]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Friends.GetAsync(3));

        StringAssert.Contains(exception.Message, "'1,5'");
    }

    [TestMethod]
    public async Task CreateAsync_SendsUserPrefixedFields()
    {
        _handler.RespondJson($$"""{"friend":{{FriendJson}}}""");

        var friend = await _client.Friends.CreateAsync(new CreateFriendRequest { Email = "grace@example.com", FirstName = "Grace", LastName = "Hopper" });

        var request = SingleRequest();
        Assert.AreEqual(HttpMethod.Post, request.Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/create_friend", request.Uri.AbsoluteUri);
        var body = BodyOf(request);
        CollectionAssert.AreEquivalent(new List<string> { "user_email", "user_first_name", "user_last_name" }, body.Keys.ToList());
        Assert.AreEqual("grace@example.com", body["user_email"].GetString());
        Assert.AreEqual("Grace", body["user_first_name"].GetString());
        Assert.AreEqual("Hopper", body["user_last_name"].GetString());
        Assert.AreEqual(90261L, friend.Id);
    }

    [TestMethod]
    public async Task CreateAsync_WithOnlyEmail_SendsOnlyEmail()
    {
        _handler.RespondJson("""{"friend":{"id":4}}""");

        await _client.Friends.CreateAsync(new CreateFriendRequest { Email = "existing@example.com" });

        CollectionAssert.AreEqual(new List<string> { "user_email" }, BodyOf(SingleRequest()).Keys.ToList());
    }

    [TestMethod]
    public async Task CreateAsync_WithEmptyEmail_ThrowsBeforeSending()
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _client.Friends.CreateAsync(new CreateFriendRequest { Email = " " }));

        Assert.IsEmpty(_handler.Requests);
    }

    [TestMethod]
    public async Task CreateManyAsync_SendsFlattenedUsers()
    {
        _handler.RespondJson($$$"""{"users":[{{{FriendJson}}},{"id":8}],"errors":{}}""");

        var friends = await _client.Friends.CreateManyAsync(
        [
            new CreateFriendRequest { Email = "alan@example.org", FirstName = "Alan", LastName = "Turing" },
            new CreateFriendRequest { Email = "existing_user@example.com" },
        ]);

        var request = SingleRequest();
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/create_friends", request.Uri.AbsoluteUri);
        StringAssert.StartsWith(request.Header("Content-Type"), "application/json");
        var body = BodyOf(request);
        CollectionAssert.AreEquivalent(
            new List<string> { "users__0__first_name", "users__0__last_name", "users__0__email", "users__1__email" },
            body.Keys.ToList());
        Assert.AreEqual("Alan", body["users__0__first_name"].GetString());
        Assert.AreEqual("Turing", body["users__0__last_name"].GetString());
        Assert.AreEqual("alan@example.org", body["users__0__email"].GetString());
        Assert.AreEqual("existing_user@example.com", body["users__1__email"].GetString());
        Assert.HasCount(2, friends);
    }

    [TestMethod]
    public async Task CreateManyAsync_WithErrorsNextToUsers_Throws()
    {
        _handler.RespondJson($$$"""{"users":[{{{FriendJson}}}],"errors":{"base":["Please supply a name for this user"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(
            () => _client.Friends.CreateManyAsync([new CreateFriendRequest { Email = "new@example.com" }]));

        Assert.AreEqual("Please supply a name for this user", Assert.ContainsSingle(exception.Errors));
    }

    [TestMethod]
    public async Task CreateManyAsync_BadRequest_Throws()
    {
        _handler.Respond(HttpStatusCode.BadRequest, """{"users":[],"errors":{"base":["That user cannot be a member of this group"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(
            () => _client.Friends.CreateManyAsync([new CreateFriendRequest { Email = "a@example.com" }]));

        Assert.AreEqual(HttpStatusCode.BadRequest, exception.StatusCode);
    }

    [TestMethod]
    public async Task CreateManyAsync_InvalidInput_ThrowsBeforeSending()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => _client.Friends.CreateManyAsync(null!));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _client.Friends.CreateManyAsync([]));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => _client.Friends.CreateManyAsync([null!]));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _client.Friends.CreateManyAsync([new CreateFriendRequest { Email = "" }]));

        Assert.IsEmpty(_handler.Requests);
    }

    [TestMethod]
    [DataRow("""{"success":true,"errors":[]}""")]
    [DataRow("""{"success":true,"errors":{}}""")]
    [DataRow("""{"success":true}""")]
    public async Task DeleteAsync_Success_AcceptsEveryErrorsShape(string json)
    {
        _handler.RespondJson(json);

        await _client.Friends.DeleteAsync(90261);

        Assert.AreEqual(HttpMethod.Post, SingleRequest().Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/delete_friend/90261", SingleRequest().Uri.AbsoluteUri);
    }

    [TestMethod]
    public async Task DeleteAsync_Failure_ThrowsWithTheMessage()
    {
        _handler.RespondJson("""{"success":false,"errors":{"base":["There was an issue deleting that friendship"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Friends.DeleteAsync(90261));

        Assert.AreEqual("There was an issue deleting that friendship", Assert.ContainsSingle(exception.Errors));
    }
}
