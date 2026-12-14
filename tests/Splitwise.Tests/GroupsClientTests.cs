using System.Net;
using System.Text.Json;
using Splitwise.Models;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class GroupsClientTests : IDisposable
{
    private const string GroupJson = """
        {
          "id": 321,
          "name": "Housemates 2020",
          "group_type": "home",
          "updated_at": "2019-08-24T14:15:22Z",
          "simplify_by_default": true,
          "members": [
            { "id": 1, "first_name": "Ada", "registration_status": "confirmed",
              "balance": [ { "currency_code": "USD", "amount": "-5.02" }, { "currency_code": "EUR", "amount": "25" } ] }
          ],
          "original_debts": [ { "from": 18523, "to": 90261, "amount": "414.5", "currency_code": "USD" } ],
          "simplified_debts": [],
          "avatar": { "original": null, "small": "https://example.com/50.png", "xxlarge": "https://example.com/1000.png" },
          "custom_avatar": false,
          "cover_photo": { "xlarge": "https://example.com/cover-500.png" },
          "invite_link": "https://www.splitwise.com/join/abQwErTyuI+12"
        }
        """;

    private readonly FakeHttpMessageHandler _handler = new();
    private readonly SplitwiseClient _client;

    public GroupsClientTests() =>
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
    public async Task ListAsync_MapsAllGroups()
    {
        _handler.RespondJson($$"""{"groups":[{"id":0,"name":"Non-group expenses"},{{GroupJson}}]}""");

        var groups = await _client.Groups.ListAsync();

        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_groups", SingleRequest().Uri.AbsoluteUri);
        Assert.HasCount(2, groups);
        Assert.AreEqual(0L, groups[0].Id);
        Assert.AreEqual(321L, groups[1].Id);
    }

    [TestMethod]
    public async Task ListAsync_WithoutGroups_ReturnsAnEmptyList()
    {
        _handler.RespondJson("{}");

        var groups = await _client.Groups.ListAsync();

        Assert.IsEmpty(groups);
    }

    [TestMethod]
    public async Task GetAsync_MapsEveryField()
    {
        _handler.RespondJson($$"""{"group":{{GroupJson}}}""");

        var group = await _client.Groups.GetAsync(321);

        Assert.AreEqual(HttpMethod.Get, SingleRequest().Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_group/321", SingleRequest().Uri.AbsoluteUri);
        Assert.AreEqual("Housemates 2020", group.Name);
        Assert.AreEqual(GroupType.Home, group.GroupType);
        Assert.AreEqual(new DateTimeOffset(2019, 8, 24, 14, 15, 22, TimeSpan.Zero), group.UpdatedAt);
        Assert.IsTrue(group.SimplifyByDefault);

        var member = Assert.ContainsSingle(group.Members);
        Assert.AreEqual(1L, member.Id);
        Assert.AreEqual("Ada", member.FirstName);
        Assert.AreEqual(RegistrationStatus.Confirmed, member.RegistrationStatus);
        Assert.HasCount(2, member.Balance);
        Assert.AreEqual(new Balance { CurrencyCode = "USD", Amount = -5.02m }, member.Balance[0]);
        Assert.AreEqual(new Balance { CurrencyCode = "EUR", Amount = 25m }, member.Balance[1]);

        Assert.AreEqual(new Debt { From = 18523, To = 90261, Amount = 414.5m, CurrencyCode = "USD" }, Assert.ContainsSingle(group.OriginalDebts));
        Assert.IsEmpty(group.SimplifiedDebts);

        Assert.IsNull(group.Avatar!.Original);
        Assert.AreEqual(new Uri("https://example.com/50.png"), group.Avatar.Small);
        Assert.AreEqual(new Uri("https://example.com/1000.png"), group.Avatar.XxLarge);
        Assert.IsNull(group.Avatar.Medium);
        Assert.IsFalse(group.CustomAvatar);
        Assert.AreEqual(new Uri("https://example.com/cover-500.png"), group.CoverPhoto!.XLarge);
        Assert.AreEqual("https://www.splitwise.com/join/abQwErTyuI+12", group.InviteLink!.OriginalString);
    }

    [TestMethod]
    public async Task GetAsync_WithOnlyTheId_UsesDefaults()
    {
        _handler.RespondJson("""{"group":{"id":5}}""");

        var group = await _client.Groups.GetAsync(5);

        Assert.AreEqual("", group.Name);
        Assert.AreEqual(GroupType.Unknown, group.GroupType);
        Assert.IsNull(group.UpdatedAt);
        Assert.IsEmpty(group.Members);
        Assert.IsEmpty(group.OriginalDebts);
        Assert.IsNull(group.Avatar);
        Assert.IsNull(group.CoverPhoto);
        Assert.IsNull(group.InviteLink);
    }

    [TestMethod]
    [DataRow("home", GroupType.Home)]
    [DataRow("trip", GroupType.Trip)]
    [DataRow("couple", GroupType.Couple)]
    [DataRow("other", GroupType.Other)]
    [DataRow("apartment", GroupType.Apartment)]
    [DataRow("house", GroupType.House)]
    [DataRow("boat", GroupType.Unknown)]
    public async Task GetAsync_MapsGroupType(string value, GroupType expected)
    {
        _handler.RespondJson($$$"""{"group":{"id":5,"group_type":"{{{value}}}"}}""");

        var group = await _client.Groups.GetAsync(5);

        Assert.AreEqual(expected, group.GroupType);
    }

    [TestMethod]
    public async Task GetAsync_WithInvalidAmount_Throws()
    {
        _handler.RespondJson("""{"group":{"id":5,"original_debts":[{"from":1,"to":2,"amount":"lots","currency_code":"USD"}]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Groups.GetAsync(5));

        StringAssert.Contains(exception.Message, "'lots'");
    }

    [TestMethod]
    public async Task GetAsync_NotFound_ThrowsNotFoundException()
    {
        _handler.Respond(HttpStatusCode.NotFound, """{"errors":{"base":["Invalid API Request: record not found"]}}""");

        await Assert.ThrowsExactlyAsync<SplitwiseNotFoundException>(() => _client.Groups.GetAsync(5));
    }

    [TestMethod]
    public async Task CreateAsync_SendsNameTypeAndFlattenedMembers()
    {
        _handler.RespondJson($$"""{"group":{{GroupJson}}}""");

        var group = await _client.Groups.CreateAsync(new CreateGroupRequest
        {
            Name = "The Brain Trust",
            GroupType = GroupType.Trip,
            SimplifyByDefault = false,
            Members =
            [
                GroupMemberRequest.ByEmail("alan@example.org", "Alan", "Turing"),
                GroupMemberRequest.ById(5823),
                GroupMemberRequest.ByEmail("grace@example.org", "Grace"),
            ],
        });

        var request = SingleRequest();
        Assert.AreEqual(HttpMethod.Post, request.Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/create_group", request.Uri.AbsoluteUri);
        StringAssert.StartsWith(request.Header("Content-Type"), "application/json");
        var body = BodyOf(request);
        CollectionAssert.AreEquivalent(
            new List<string>
            {
                "name", "group_type", "simplify_by_default",
                "users__0__first_name", "users__0__last_name", "users__0__email",
                "users__1__user_id",
                "users__2__first_name", "users__2__email",
            },
            body.Keys.ToList());
        Assert.AreEqual("The Brain Trust", body["name"].GetString());
        Assert.AreEqual("trip", body["group_type"].GetString());
        Assert.IsFalse(body["simplify_by_default"].GetBoolean());
        Assert.AreEqual("Alan", body["users__0__first_name"].GetString());
        Assert.AreEqual("Turing", body["users__0__last_name"].GetString());
        Assert.AreEqual("alan@example.org", body["users__0__email"].GetString());
        Assert.AreEqual(5823L, body["users__1__user_id"].GetInt64());
        Assert.AreEqual(321L, group.Id);
    }

    [TestMethod]
    public async Task CreateAsync_WithOnlyAName_SendsOnlyTheName()
    {
        _handler.RespondJson("""{"group":{"id":9,"name":"Trip"}}""");

        await _client.Groups.CreateAsync(new CreateGroupRequest { Name = "Trip" });

        CollectionAssert.AreEqual(new List<string> { "name" }, BodyOf(SingleRequest()).Keys.ToList());
    }

    [TestMethod]
    public async Task CreateAsync_WithUnknownGroupType_ThrowsBeforeSending()
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => _client.Groups.CreateAsync(new CreateGroupRequest { Name = "Trip", GroupType = GroupType.Unknown }));

        Assert.IsEmpty(_handler.Requests);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("  ")]
    public async Task CreateAsync_WithEmptyName_ThrowsBeforeSending(string name)
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _client.Groups.CreateAsync(new CreateGroupRequest { Name = name }));

        Assert.IsEmpty(_handler.Requests);
    }

    [TestMethod]
    public async Task CreateAsync_WithBaseErrors_Throws()
    {
        _handler.Respond(HttpStatusCode.BadRequest, """{"errors":{"base":["Name can't be blank"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(
            () => _client.Groups.CreateAsync(new CreateGroupRequest { Name = "x" }));

        Assert.AreEqual("Name can't be blank", Assert.ContainsSingle(exception.Errors));
    }

    [TestMethod]
    public async Task DeleteAsync_PostsToTheGroup()
    {
        _handler.RespondJson("""{"success":true}""");

        await _client.Groups.DeleteAsync(321);

        Assert.AreEqual(HttpMethod.Post, SingleRequest().Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/delete_group/321", SingleRequest().Uri.AbsoluteUri);
    }

    [TestMethod]
    public async Task DeleteAsync_SuccessFalse_Throws()
    {
        _handler.RespondJson("""{"success":false}""");

        await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Groups.DeleteAsync(321));
    }

    [TestMethod]
    public async Task UndeleteAsync_PostsToTheGroup()
    {
        _handler.RespondJson("""{"success":true}""");

        await _client.Groups.UndeleteAsync(321);

        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/undelete_group/321", SingleRequest().Uri.AbsoluteUri);
    }

    [TestMethod]
    public async Task UndeleteAsync_Failure_ThrowsWithTheMessage()
    {
        _handler.RespondJson("""{"success":false,"errors":["You do not have permission to undelete this group."]}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Groups.UndeleteAsync(321));

        Assert.AreEqual("You do not have permission to undelete this group.", Assert.ContainsSingle(exception.Errors));
    }

    [TestMethod]
    public async Task AddUserAsync_ById_SendsGroupAndUserId()
    {
        _handler.RespondJson("""{"success":true,"user":{"id":5823,"first_name":"Alan"},"errors":{}}""");

        var user = await _client.Groups.AddUserAsync(321, GroupMemberRequest.ById(5823));

        var request = SingleRequest();
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/add_user_to_group", request.Uri.AbsoluteUri);
        var body = BodyOf(request);
        CollectionAssert.AreEquivalent(new List<string> { "group_id", "user_id" }, body.Keys.ToList());
        Assert.AreEqual(321L, body["group_id"].GetInt64());
        Assert.AreEqual(5823L, body["user_id"].GetInt64());
        Assert.AreEqual(5823L, user!.Id);
    }

    [TestMethod]
    public async Task AddUserAsync_ByEmail_SendsNameAndEmail()
    {
        _handler.RespondJson("""{"success":true,"user":{},"errors":{}}""");

        var user = await _client.Groups.AddUserAsync(321, GroupMemberRequest.ByEmail("alan@example.org", "Alan", "Turing"));

        var body = BodyOf(SingleRequest());
        CollectionAssert.AreEquivalent(new List<string> { "group_id", "first_name", "last_name", "email" }, body.Keys.ToList());
        Assert.AreEqual("alan@example.org", body["email"].GetString());
        Assert.IsNull(user, "Splitwise returned an empty user object.");
    }

    [TestMethod]
    public async Task AddUserAsync_Failure_Throws()
    {
        _handler.RespondJson("""{"success":false,"user":null,"errors":{"base":["That user cannot be a member of this group"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(
            () => _client.Groups.AddUserAsync(321, GroupMemberRequest.ById(1)));

        Assert.AreEqual("That user cannot be a member of this group", Assert.ContainsSingle(exception.Errors));
    }

    // Splitwise documents "errors" as an object here, but sends [] in a similar response elsewhere.
    [TestMethod]
    public async Task SuccessOnlyCalls_AcceptAnEmptyErrorsArray()
    {
        _handler.RespondJson("""{"success":true,"errors":[]}""");
        _handler.RespondJson("""{"success":true,"errors":[]}""");
        _handler.RespondJson("""{"success":true,"errors":[]}""");

        await _client.Groups.DeleteAsync(1);
        await _client.Groups.UndeleteAsync(1);
        await _client.Groups.RemoveUserAsync(1, 2);

        Assert.HasCount(3, _handler.Requests);
    }

    [TestMethod]
    public async Task RemoveUserAsync_SendsGroupAndUserId()
    {
        _handler.RespondJson("""{"success":true,"errors":{}}""");

        await _client.Groups.RemoveUserAsync(321, 5823);

        var request = SingleRequest();
        Assert.AreEqual(HttpMethod.Post, request.Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/remove_user_from_group", request.Uri.AbsoluteUri);
        var body = BodyOf(request);
        CollectionAssert.AreEquivalent(new List<string> { "group_id", "user_id" }, body.Keys.ToList());
        Assert.AreEqual(321L, body["group_id"].GetInt64());
        Assert.AreEqual(5823L, body["user_id"].GetInt64());
    }

    [TestMethod]
    public async Task RemoveUserAsync_NonZeroBalance_Throws()
    {
        _handler.RespondJson("""{"success":false,"errors":{"base":["The user has a non-zero balance"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Groups.RemoveUserAsync(321, 5823));

        Assert.AreEqual("The user has a non-zero balance", Assert.ContainsSingle(exception.Errors));
    }

    [TestMethod]
    public void GroupMemberRequest_ByEmail_RequiresEmailAndFirstName()
    {
        Assert.ThrowsExactly<ArgumentException>(() => GroupMemberRequest.ByEmail("", "Alan"));
        Assert.ThrowsExactly<ArgumentException>(() => GroupMemberRequest.ByEmail("alan@example.org", " "));
    }

    [TestMethod]
    public async Task NullArguments_Throw()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => _client.Groups.CreateAsync(null!));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => _client.Groups.AddUserAsync(1, null!));

        Assert.IsEmpty(_handler.Requests);
    }
}
