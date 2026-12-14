using System.Net;
using System.Text.Json;
using Splitwise.Internal;
using Splitwise.Models;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class CommentsClientTests : IDisposable
{
    private const string CommentJson = """
        {
          "id": 79800950,
          "content": "John D. updated this transaction: - The cost changed from $6.99 to $8.99",
          "comment_type": "System",
          "relation_type": "ExpenseComment",
          "relation_id": 855870953,
          "created_at": "2019-08-24T14:15:22Z",
          "deleted_at": null,
          "user": { "id": 491923, "first_name": "Jane", "last_name": "Doe", "picture": { "medium": "https://example.com/m.png" } }
        }
        """;

    private readonly FakeHttpMessageHandler _handler = new();
    private readonly SplitwiseClient _client;

    public CommentsClientTests() =>
        _client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key", MaxRetries = 0 }, _handler);

    public void Dispose()
    {
        _client.Dispose();
        _handler.Dispose();
    }

    private RecordedRequest SingleRequest() => Assert.ContainsSingle(_handler.Requests);

    [TestMethod]
    public async Task ListAsync_SendsTheExpenseIdAndMapsEveryField()
    {
        _handler.RespondJson($$"""{"comments":[{{CommentJson}}]}""");

        var comments = await _client.Comments.ListAsync(855870953);

        Assert.AreEqual(HttpMethod.Get, SingleRequest().Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_comments?expense_id=855870953", SingleRequest().Uri.AbsoluteUri);
        var comment = Assert.ContainsSingle(comments);
        Assert.AreEqual(79800950L, comment.Id);
        StringAssert.StartsWith(comment.Content, "John D. updated");
        Assert.AreEqual(CommentType.System, comment.CommentType);
        Assert.AreEqual(CommentRelationType.Expense, comment.RelationType);
        Assert.AreEqual(855870953L, comment.RelationId);
        Assert.AreEqual(new DateTimeOffset(2019, 8, 24, 14, 15, 22, TimeSpan.Zero), comment.CreatedAt);
        Assert.IsNull(comment.DeletedAt);
        Assert.IsFalse(comment.IsDeleted);
        Assert.AreEqual(new CommentUser { Id = 491923, FirstName = "Jane", LastName = "Doe", Picture = new Uri("https://example.com/m.png") }, comment.User);
    }

    [TestMethod]
    public async Task ListAsync_WithoutComments_ReturnsAnEmptyList()
    {
        _handler.RespondJson("""{"comments":[]}""");

        Assert.IsEmpty(await _client.Comments.ListAsync(1));
    }

    [TestMethod]
    [DataRow("System", CommentType.System)]
    [DataRow("User", CommentType.User)]
    [DataRow("Bot", CommentType.Unknown)]
    public async Task ListAsync_MapsCommentType(string value, CommentType expected)
    {
        _handler.RespondJson($$$"""{"comments":[{"id":1,"comment_type":"{{{value}}}"}]}""");

        var comment = Assert.ContainsSingle(await _client.Comments.ListAsync(1));

        Assert.AreEqual(expected, comment.CommentType);
    }

    [TestMethod]
    public async Task ListAsync_WithOnlyTheId_UsesDefaults()
    {
        _handler.RespondJson("""{"comments":[{"id":1}]}""");

        var comment = Assert.ContainsSingle(await _client.Comments.ListAsync(1));

        Assert.AreEqual("", comment.Content);
        Assert.AreEqual(CommentType.Unknown, comment.CommentType);
        Assert.AreEqual(CommentRelationType.Unknown, comment.RelationType);
        Assert.AreEqual(0L, comment.RelationId);
        Assert.IsNull(comment.CreatedAt);
        Assert.IsNull(comment.User);
    }

    [TestMethod]
    public async Task ListAsync_ExpenseNotFound_ThrowsNotFoundException()
    {
        _handler.Respond(HttpStatusCode.NotFound, """{"errors":{"base":["Invalid API Request: record not found"]}}""");

        await Assert.ThrowsExactlyAsync<SplitwiseNotFoundException>(() => _client.Comments.ListAsync(1));
    }

    [TestMethod]
    public async Task CreateAsync_PostsExpenseIdAndContent()
    {
        _handler.RespondJson("""{"comment":{"id":5,"content":"Does this include the delivery fee?","comment_type":"User","relation_type":"ExpenseComment","relation_id":5123}}""");

        var comment = await _client.Comments.CreateAsync(5123, "Does this include the delivery fee?");

        var request = SingleRequest();
        Assert.AreEqual(HttpMethod.Post, request.Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/create_comment", request.Uri.AbsoluteUri);
        StringAssert.StartsWith(request.Header("Content-Type"), "application/json");
        using var body = JsonDocument.Parse(request.Body!);
        CollectionAssert.AreEquivalent(new List<string> { "expense_id", "content" }, body.RootElement.EnumerateObject().Select(p => p.Name).ToList());
        Assert.AreEqual(5123L, body.RootElement.GetProperty("expense_id").GetInt64());
        Assert.AreEqual("Does this include the delivery fee?", body.RootElement.GetProperty("content").GetString());
        Assert.AreEqual(5L, comment.Id);
        Assert.AreEqual(CommentType.User, comment.CommentType);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public async Task CreateAsync_WithoutContent_ThrowsBeforeSending(string? content)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _client.Comments.CreateAsync(1, content!));

        Assert.IsEmpty(_handler.Requests);
    }

    [TestMethod]
    public async Task CreateAsync_WithoutCommentInResponse_Throws()
    {
        _handler.RespondJson("{}");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Comments.CreateAsync(1, "Hi"));

        StringAssert.Contains(exception.Message, "'comment'");
    }

    [TestMethod]
    public async Task DeleteAsync_ReturnsTheDeletedComment()
    {
        _handler.RespondJson("""{"comment":{"id":5,"content":"Hi","deleted_at":"2020-01-02T03:04:05Z"}}""");

        var comment = await _client.Comments.DeleteAsync(5);

        Assert.AreEqual(HttpMethod.Post, SingleRequest().Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/delete_comment/5", SingleRequest().Uri.AbsoluteUri);
        Assert.IsTrue(comment.IsDeleted);
        Assert.AreEqual(new DateTimeOffset(2020, 1, 2, 3, 4, 5, TimeSpan.Zero), comment.DeletedAt);
    }

    [TestMethod]
    public async Task DeleteAsync_Forbidden_ThrowsForbiddenException()
    {
        _handler.Respond(HttpStatusCode.Forbidden, """{"errors":{"base":["Invalid API request: you do not have permission to perform that action"]}}""");

        await Assert.ThrowsExactlyAsync<SplitwiseForbiddenException>(() => _client.Comments.DeleteAsync(5));
    }
}

[TestClass]
public sealed class EndpointTests
{
    [TestMethod]
    public void CreateRequest_AddsEscapedQueryParametersAndSkipsNulls()
    {
        var endpoint = new Endpoint(HttpMethod.Get, "/get_expenses");

        using var request = endpoint.CreateRequest(query:
        [
            new("group_id", "5"),
            new("dated_after", null),
            new("q", "a b&c=d"),
        ]);

        Assert.AreEqual("get_expenses?group_id=5&q=a%20b%26c%3Dd", request.RequestUri!.OriginalString);
    }

    [TestMethod]
    public void CreateRequest_FillsInTheId()
    {
        using var request = new Endpoint(HttpMethod.Post, "/delete_comment/{id}").CreateRequest(42);

        Assert.AreEqual("delete_comment/42", request.RequestUri!.OriginalString);
        Assert.AreEqual(HttpMethod.Post, request.Method);
    }

    [TestMethod]
    public void CreateRequest_WithoutTheNeededId_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new Endpoint(HttpMethod.Get, "/get_user/{id}").CreateRequest());
    }
}
