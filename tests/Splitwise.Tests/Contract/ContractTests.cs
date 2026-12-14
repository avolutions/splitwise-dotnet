using System.Net;
using System.Text.Json.Nodes;
using Splitwise.Models;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests.Contract;

/// <summary>
/// Runs every endpoint of the bundled spec through the real client: the request must go to the documented method and
/// path, a response built from the documented schema must be readable, the spec's own response examples must give
/// the documented outcome, and every documented error status must raise its exception type.
/// </summary>
/// <remarks>
/// After a spec update these tests fail if Splitwise changed a response in a way the client cannot read.
/// </remarks>
[TestClass]
public sealed class ContractTests
{
    private const long Id = 1;

    // One call per endpoint, keyed like "GET /get_user/{id}". Every endpoint of the spec must be listed.
    private static readonly Dictionary<string, Func<ISplitwiseClient, Task>> Calls = new()
    {
        ["GET /get_current_user"] = c => c.Users.GetCurrentAsync(),
        ["GET /get_user/{id}"] = c => c.Users.GetAsync(Id),
        ["POST /update_user/{id}"] = c => c.Users.UpdateAsync(Id, new UpdateUserRequest { FirstName = "Ada" }),

        ["GET /get_groups"] = c => c.Groups.ListAsync(),
        ["GET /get_group/{id}"] = c => c.Groups.GetAsync(Id),
        ["POST /create_group"] = c => c.Groups.CreateAsync(new CreateGroupRequest { Name = "Trip", Members = [GroupMemberRequest.ById(2)] }),
        ["POST /delete_group/{id}"] = c => c.Groups.DeleteAsync(Id),
        ["POST /undelete_group/{id}"] = c => c.Groups.UndeleteAsync(Id),
        ["POST /add_user_to_group"] = c => c.Groups.AddUserAsync(Id, GroupMemberRequest.ById(2)),
        ["POST /remove_user_from_group"] = c => c.Groups.RemoveUserAsync(Id, 2),

        ["GET /get_friends"] = c => c.Friends.ListAsync(),
        ["GET /get_friend/{id}"] = c => c.Friends.GetAsync(Id),
        ["POST /create_friend"] = c => c.Friends.CreateAsync(new CreateFriendRequest { Email = "ada@example.com" }),
        ["POST /create_friends"] = c => c.Friends.CreateManyAsync([new CreateFriendRequest { Email = "ada@example.com" }]),
        ["POST /delete_friend/{id}"] = c => c.Friends.DeleteAsync(Id),

        ["GET /get_expenses"] = c => c.Expenses.ListAsync(),
        ["GET /get_expense/{id}"] = c => c.Expenses.GetAsync(Id),
        ["POST /create_expense"] = c => c.Expenses.CreateAsync(ExpenseRequest.SplitEqually(Id, 10m, "Brunch")),
        ["POST /update_expense/{id}"] = c => c.Expenses.UpdateAsync(Id, new ExpenseUpdate { Description = "Brunch" }),
        ["POST /delete_expense/{id}"] = c => c.Expenses.DeleteAsync(Id),
        ["POST /undelete_expense/{id}"] = c => c.Expenses.UndeleteAsync(Id),

        ["GET /get_comments"] = c => c.Comments.ListAsync(Id),
        ["POST /create_comment"] = c => c.Comments.CreateAsync(Id, "Hi"),
        ["POST /delete_comment/{id}"] = c => c.Comments.DeleteAsync(Id),

        ["GET /get_notifications"] = c => c.Notifications.ListAsync(),

        ["GET /get_currencies"] = c => c.Other.GetCurrenciesAsync(),
        ["GET /get_categories"] = c => c.Other.GetCategoriesAsync(),
    };

    public static IEnumerable<object[]> Endpoints() =>
        BundledSpec.Operations().Select(o => new object[] { $"{o.Method} {o.Path}" });

    public static IEnumerable<object[]> ResponseExamples() =>
        from operation in BundledSpec.Operations()
        let content = operation.Operation["responses"]?["200"]?["content"]?["application/json"]
        where content?["examples"] is JsonObject
        from example in content!["examples"]!.AsObject()
        select new object[] { $"{operation.Method} {operation.Path}", example.Key };

    public static IEnumerable<object[]> ErrorResponses() =>
        from operation in BundledSpec.Operations()
        from response in operation.Operation["responses"]!.AsObject()
        where response.Key is "400" or "401" or "403" or "404"
        select new object[] { $"{operation.Method} {operation.Path}", response.Key };

    [TestMethod]
    public void EveryEndpointOfTheSpec_HasACall()
    {
        var endpoints = BundledSpec.Operations().Select(o => $"{o.Method} {o.Path}").ToHashSet();

        var missing = endpoints.Except(Calls.Keys).Order(StringComparer.Ordinal).ToList();
        var unknown = Calls.Keys.Except(endpoints).Order(StringComparer.Ordinal).ToList();

        Assert.IsEmpty(missing, "Add a call to ContractTests for: " + string.Join(", ", missing));
        Assert.IsEmpty(unknown, "Not in the spec any more: " + string.Join(", ", unknown));
    }

    [TestMethod]
    [DynamicData(nameof(Endpoints))]
    public async Task Call_SendsTheDocumentedRequestAndReadsTheDocumentedResponse(string endpoint)
    {
        var body = ExampleBuilder.Build(SuccessSchema(endpoint), successful: true)!.ToJsonString();
        using var handler = new FakeHttpMessageHandler();
        handler.RespondJson(body);
        using var client = CreateClient(handler);

        try
        {
            await Calls[endpoint](client);
        }
        catch (SplitwiseApiException exception)
        {
            Assert.Fail($"{endpoint} could not read a response built from its schema: {exception.Message}\nResponse: {body}");
        }

        AssertRequestMatches(endpoint, Assert.ContainsSingle(handler.Requests));
    }

    [TestMethod]
    [DynamicData(nameof(ResponseExamples))]
    public async Task SpecExample_GivesTheDocumentedOutcome(string endpoint, string exampleName)
    {
        var (method, path) = Split(endpoint);
        var value = BundledSpec.Root["paths"]![path]![method.ToLowerInvariant()]!["responses"]!["200"]!["content"]!["application/json"]!
            ["examples"]![exampleName]!["value"]!;
        using var handler = new FakeHttpMessageHandler();
        handler.RespondJson(value.ToJsonString());
        using var client = CreateClient(handler);

        var reportsFailure = value["success"]?.GetValue<bool>() == false || HasErrors(value["errors"]);
        if (reportsFailure)
        {
            await Assert.ThrowsAsync<SplitwiseApiException>(() => Calls[endpoint](client), $"Example '{exampleName}' reports a failure.");
        }
        else
        {
            await Calls[endpoint](client);
        }
    }

    [TestMethod]
    [DynamicData(nameof(ErrorResponses))]
    public async Task DocumentedErrorStatus_ThrowsItsExceptionType(string endpoint, string status)
    {
        var (method, path) = Split(endpoint);
        var response = BundledSpec.Resolve(BundledSpec.Root["paths"]![path]![method.ToLowerInvariant()]!["responses"]![status]!.AsObject());
        var schema = response["content"]?["application/json"]?["schema"]?.AsObject();
        var body = schema is null ? "{}" : ExampleBuilder.Build(schema, successful: false)!.ToJsonString();
        using var handler = new FakeHttpMessageHandler();
        handler.Respond((HttpStatusCode)int.Parse(status, System.Globalization.CultureInfo.InvariantCulture), body);
        using var client = CreateClient(handler);

        var exception = await Assert.ThrowsAsync<SplitwiseApiException>(() => Calls[endpoint](client));

        var expected = status switch
        {
            "401" => typeof(SplitwiseAuthenticationException),
            "403" => typeof(SplitwiseForbiddenException),
            "404" => typeof(SplitwiseNotFoundException),
            _ => typeof(SplitwiseApiException),
        };
        Assert.AreEqual(expected, exception.GetType());
        Assert.IsNotEmpty(exception.Errors, $"The documented error body should give a message: {body}");
    }

    private static SplitwiseClient CreateClient(FakeHttpMessageHandler handler) =>
        new(new SplitwiseClientOptions { ApiKey = "key", MaxRetries = 0 }, handler);

    private static (string Method, string Path) Split(string endpoint) =>
        (endpoint[..endpoint.IndexOf(' ', StringComparison.Ordinal)], endpoint[(endpoint.IndexOf(' ', StringComparison.Ordinal) + 1)..]);

    private static JsonObject SuccessSchema(string endpoint)
    {
        var (method, path) = Split(endpoint);
        return BundledSpec.Root["paths"]![path]![method.ToLowerInvariant()]!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!.AsObject();
    }

    private static void AssertRequestMatches(string endpoint, RecordedRequest request)
    {
        var (method, path) = Split(endpoint);
        Assert.AreEqual(method, request.Method.Method, endpoint);
        var expectedPath = "/api/v3.0" + path.Replace("{id}", Id.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.AreEqual(expectedPath, request.Uri.AbsolutePath, endpoint);
    }

    private static bool HasErrors(JsonNode? errors) => errors switch
    {
        JsonArray array => array.Count > 0,
        JsonObject map => map.Count > 0,
        JsonValue value => value.GetValueKind() == System.Text.Json.JsonValueKind.String,
        _ => false,
    };
}
