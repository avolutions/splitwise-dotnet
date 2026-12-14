using System.Net;
using Splitwise.Models;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class ExpensesClientTests : IDisposable
{
    private const string ExpenseJson = """
        {
          "id": 51023,
          "group_id": 391,
          "friendship_id": null,
          "expense_bundle_id": null,
          "description": "Brunch",
          "repeats": true,
          "repeat_interval": "monthly",
          "email_reminder": true,
          "email_reminder_in_advance": 2,
          "next_repeat": "2012-06-02T13:00:00Z",
          "details": "Eggs and coffee",
          "comments_count": 1,
          "payment": false,
          "transaction_confirmed": false,
          "cost": "25.0",
          "currency_code": "USD",
          "repayments": [ { "from": 6788709, "to": 270896089, "amount": "12.5" } ],
          "date": "2012-05-02T13:00:00Z",
          "created_at": "2012-07-27T06:17:09Z",
          "created_by": { "id": 270896089, "first_name": "Ada" },
          "updated_at": "2012-12-23T05:47:02Z",
          "updated_by": null,
          "deleted_at": null,
          "deleted_by": null,
          "category": { "id": 5, "name": "Electricity" },
          "receipt": { "large": null, "original": null },
          "users": [
            { "user": { "id": 270896089, "first_name": "Ada", "last_name": "Lovelace", "picture": { "medium": "https://example.com/m.png" } },
              "user_id": 270896089, "paid_share": "25.0", "owed_share": "12.5", "net_balance": "12.5" },
            { "user_id": 6788709, "paid_share": "0.0", "owed_share": "12.5", "net_balance": "-12.5" }
          ],
          "comments": [ { "id": 79800950, "content": "Thanks!", "comment_type": "User" } ]
        }
        """;

    private readonly FakeHttpMessageHandler _handler = new();
    private readonly SplitwiseClient _client;

    public ExpensesClientTests() =>
        _client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key", MaxRetries = 0 }, _handler);

    public void Dispose()
    {
        _client.Dispose();
        _handler.Dispose();
    }

    // A page with the given IDs.
    private static string Page(params long[] ids) =>
        $$"""{"expenses":[{{string.Join(",", ids.Select(id => $$"""{"id":{{id}},"cost":"1.00"}"""))}}]}""";

    private static async Task<List<T>> ToListAsync<T>(IAsyncEnumerable<T> items)
    {
        var list = new List<T>();
        await foreach (var item in items)
        {
            list.Add(item);
        }
        return list;
    }

    [TestMethod]
    public async Task GetAsync_MapsEveryField()
    {
        _handler.RespondJson($$"""{"expense":{{ExpenseJson}}}""");

        var expense = await _client.Expenses.GetAsync(51023);

        var request = Assert.ContainsSingle(_handler.Requests);
        Assert.AreEqual(HttpMethod.Get, request.Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_expense/51023", request.Uri.AbsoluteUri);

        Assert.AreEqual(51023L, expense.Id);
        Assert.AreEqual(391L, expense.GroupId);
        Assert.IsNull(expense.FriendshipId);
        Assert.IsNull(expense.ExpenseBundleId);
        Assert.AreEqual("Brunch", expense.Description);
        Assert.AreEqual("Eggs and coffee", expense.Details);
        Assert.AreEqual(25.0m, expense.Cost);
        Assert.AreEqual("USD", expense.CurrencyCode);
        Assert.AreEqual(new DateTimeOffset(2012, 5, 2, 13, 0, 0, TimeSpan.Zero), expense.Date);
        Assert.IsFalse(expense.Payment);
        Assert.IsFalse(expense.TransactionConfirmed);
        Assert.AreEqual(new ExpenseCategory { Id = 5, Name = "Electricity" }, expense.Category);

        Assert.IsTrue(expense.Repeats);
        Assert.AreEqual(RepeatInterval.Monthly, expense.RepeatInterval);
        Assert.IsTrue(expense.EmailReminder);
        Assert.AreEqual(2, expense.EmailReminderInAdvance);
        Assert.AreEqual(new DateTimeOffset(2012, 6, 2, 13, 0, 0, TimeSpan.Zero), expense.NextRepeat);

        Assert.HasCount(2, expense.Users);
        var ada = expense.Users[0];
        Assert.AreEqual(270896089L, ada.UserId);
        Assert.AreEqual("Lovelace", ada.User!.LastName);
        Assert.AreEqual(new Uri("https://example.com/m.png"), ada.User.Picture);
        Assert.AreEqual(25.0m, ada.PaidShare);
        Assert.AreEqual(12.5m, ada.OwedShare);
        Assert.AreEqual(12.5m, ada.NetBalance);
        Assert.IsNull(expense.Users[1].User);
        Assert.AreEqual(-12.5m, expense.Users[1].NetBalance);

        Assert.AreEqual(new Repayment { From = 6788709, To = 270896089, Amount = 12.5m }, Assert.ContainsSingle(expense.Repayments));
        Assert.AreEqual(1, expense.CommentsCount);
        Assert.AreEqual("Thanks!", Assert.ContainsSingle(expense.Comments).Content);
        Assert.IsNull(expense.Receipt!.Large);

        Assert.AreEqual(new DateTimeOffset(2012, 7, 27, 6, 17, 9, TimeSpan.Zero), expense.CreatedAt);
        Assert.AreEqual(270896089L, expense.CreatedBy!.Id);
        Assert.AreEqual(new DateTimeOffset(2012, 12, 23, 5, 47, 2, TimeSpan.Zero), expense.UpdatedAt);
        Assert.IsNull(expense.UpdatedBy);
        Assert.IsNull(expense.DeletedAt);
        Assert.IsNull(expense.DeletedBy);
        Assert.IsFalse(expense.IsDeleted);
    }

    [TestMethod]
    public async Task GetAsync_WithOnlyTheId_UsesDefaults()
    {
        _handler.RespondJson("""{"expense":{"id":1}}""");

        var expense = await _client.Expenses.GetAsync(1);

        Assert.AreEqual("", expense.Description);
        Assert.AreEqual(0m, expense.Cost);
        Assert.AreEqual(RepeatInterval.Unknown, expense.RepeatInterval);
        Assert.IsEmpty(expense.Users);
        Assert.IsEmpty(expense.Repayments);
        Assert.IsEmpty(expense.Comments);
        Assert.IsNull(expense.Category);
        Assert.IsNull(expense.NextRepeat);
        Assert.IsNull(expense.CreatedBy);
    }

    [TestMethod]
    public async Task GetAsync_DeletedExpense_HasDeletedAtAndDeletedBy()
    {
        _handler.RespondJson("""{"expense":{"id":1,"deleted_at":"2020-01-01T00:00:00Z","deleted_by":{"id":7,"first_name":"Al"}}}""");

        var expense = await _client.Expenses.GetAsync(1);

        Assert.IsTrue(expense.IsDeleted);
        Assert.AreEqual(7L, expense.DeletedBy!.Id);
    }

    [TestMethod]
    [DataRow("never", RepeatInterval.Never)]
    [DataRow("weekly", RepeatInterval.Weekly)]
    [DataRow("fortnightly", RepeatInterval.Fortnightly)]
    [DataRow("monthly", RepeatInterval.Monthly)]
    [DataRow("yearly", RepeatInterval.Yearly)]
    [DataRow("daily", RepeatInterval.Unknown)]
    public async Task GetAsync_MapsRepeatInterval(string value, RepeatInterval expected)
    {
        _handler.RespondJson($$$"""{"expense":{"id":1,"repeat_interval":"{{{value}}}"}}""");

        Assert.AreEqual(expected, (await _client.Expenses.GetAsync(1)).RepeatInterval);
    }

    [TestMethod]
    public async Task GetAsync_WithInvalidCost_Throws()
    {
        _handler.RespondJson("""{"expense":{"id":1,"cost":"25,00"}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Expenses.GetAsync(1));

        StringAssert.Contains(exception.Message, "'25,00'");
    }

    [TestMethod]
    public async Task GetAsync_NotFound_ThrowsNotFoundException()
    {
        _handler.Respond(HttpStatusCode.NotFound, """{"errors":{"base":["Invalid API Request: record not found"]}}""");

        await Assert.ThrowsExactlyAsync<SplitwiseNotFoundException>(() => _client.Expenses.GetAsync(1));
    }

    [TestMethod]
    public async Task ListAsync_WithoutQuery_SendsNoParameters()
    {
        _handler.RespondJson(Page(1, 2));

        var expenses = await _client.Expenses.ListAsync();

        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_expenses", Assert.ContainsSingle(_handler.Requests).Uri.AbsoluteUri);
        CollectionAssert.AreEqual(new List<long> { 1, 2 }, expenses.Select(e => e.Id).ToList());
    }

    [TestMethod]
    public async Task ListAsync_SendsEveryFilter()
    {
        _handler.RespondJson(Page());

        await _client.Expenses.ListAsync(new ExpenseQuery
        {
            GroupId = 391,
            FriendId = 4818,
            DatedAfter = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero),
            DatedBefore = new DateTimeOffset(2020, 12, 31, 23, 59, 59, TimeSpan.Zero),
            UpdatedAfter = new DateTimeOffset(2021, 1, 1, 2, 0, 0, TimeSpan.FromHours(2)),
            UpdatedBefore = new DateTimeOffset(2021, 6, 1, 0, 0, 0, TimeSpan.Zero),
            Limit = 50,
            Offset = 100,
        });

        Assert.AreEqual(
            "https://secure.splitwise.com/api/v3.0/get_expenses?group_id=391&friend_id=4818"
            + "&dated_after=2020-01-01T00%3A00%3A00Z&dated_before=2020-12-31T23%3A59%3A59Z"
            + "&updated_after=2021-01-01T00%3A00%3A00Z&updated_before=2021-06-01T00%3A00%3A00Z"
            + "&limit=50&offset=100",
            Assert.ContainsSingle(_handler.Requests).Uri.AbsoluteUri);
    }

    [TestMethod]
    public async Task ListAsync_WithoutExpenses_ReturnsAnEmptyList()
    {
        _handler.RespondJson("{}");

        Assert.IsEmpty(await _client.Expenses.ListAsync());
    }

    [TestMethod]
    [DataRow(-1, null)]
    [DataRow(null, -1)]
    public async Task ListAsync_NegativeLimitOrOffset_ThrowsBeforeSending(int? limit, int? offset)
    {
        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
            () => _client.Expenses.ListAsync(new ExpenseQuery { Limit = limit, Offset = offset }));

        Assert.IsEmpty(_handler.Requests);
    }

    [TestMethod]
    public async Task ListAllAsync_FetchesPagesUntilAShortPage()
    {
        _handler.RespondJson(Page(1, 2));
        _handler.RespondJson(Page(3, 4));
        _handler.RespondJson(Page(5));

        var expenses = await ToListAsync(_client.Expenses.ListAllAsync(new ExpenseQuery { GroupId = 7, Limit = 2 }));

        CollectionAssert.AreEqual(new List<long> { 1, 2, 3, 4, 5 }, expenses.Select(e => e.Id).ToList());
        CollectionAssert.AreEqual(
            new List<string>
            {
                "https://secure.splitwise.com/api/v3.0/get_expenses?group_id=7&limit=2&offset=0",
                "https://secure.splitwise.com/api/v3.0/get_expenses?group_id=7&limit=2&offset=2",
                "https://secure.splitwise.com/api/v3.0/get_expenses?group_id=7&limit=2&offset=4",
            },
            _handler.Requests.Select(r => r.Uri.AbsoluteUri).ToList());
    }

    [TestMethod]
    public async Task ListAllAsync_FullLastPage_EndsOnTheEmptyPage()
    {
        _handler.RespondJson(Page(1, 2));
        _handler.RespondJson(Page());

        var expenses = await ToListAsync(_client.Expenses.ListAllAsync(new ExpenseQuery { Limit = 2 }));

        Assert.HasCount(2, expenses);
        Assert.HasCount(2, _handler.Requests);
    }

    [TestMethod]
    public async Task ListAllAsync_Defaults_UsePageSize100FromOffset0()
    {
        _handler.RespondJson(Page(1));

        await ToListAsync(_client.Expenses.ListAllAsync());

        Assert.AreEqual(
            "https://secure.splitwise.com/api/v3.0/get_expenses?limit=100&offset=0",
            Assert.ContainsSingle(_handler.Requests).Uri.AbsoluteUri);
    }

    [TestMethod]
    public async Task ListAllAsync_StartsAtTheGivenOffset()
    {
        _handler.RespondJson(Page(1));

        await ToListAsync(_client.Expenses.ListAllAsync(new ExpenseQuery { Offset = 40, Limit = 10 }));

        Assert.AreEqual(
            "https://secure.splitwise.com/api/v3.0/get_expenses?limit=10&offset=40",
            Assert.ContainsSingle(_handler.Requests).Uri.AbsoluteUri);
    }

    [TestMethod]
    public async Task ListAllAsync_StoppingEarly_SendsNoFurtherRequests()
    {
        _handler.RespondJson(Page(1, 2));

        await foreach (var expense in _client.Expenses.ListAllAsync(new ExpenseQuery { Limit = 2 }))
        {
            Assert.AreEqual(1L, expense.Id);
            break;
        }

        Assert.HasCount(1, _handler.Requests);
    }

    [TestMethod]
    [DataRow(0, null)]
    [DataRow(-5, null)]
    [DataRow(null, -1)]
    public void ListAllAsync_InvalidPaging_ThrowsOnTheCall(int? limit, int? offset)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => _client.Expenses.ListAllAsync(new ExpenseQuery { Limit = limit, Offset = offset }));
    }

    [TestMethod]
    public async Task ListAllAsync_Cancellation_StopsEnumeration()
    {
        using var cancellation = new CancellationTokenSource();
        _handler.RespondJson(Page(1, 2));

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in _client.Expenses.ListAllAsync(new ExpenseQuery { Limit = 2 }).WithCancellation(cancellation.Token))
            {
                await cancellation.CancelAsync();
            }
        });

        Assert.HasCount(1, _handler.Requests);
    }

    [TestMethod]
    public async Task DeleteAsync_PostsToTheExpense()
    {
        _handler.RespondJson("""{"success":true}""");

        await _client.Expenses.DeleteAsync(51023);

        var request = Assert.ContainsSingle(_handler.Requests);
        Assert.AreEqual(HttpMethod.Post, request.Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/delete_expense/51023", request.Uri.AbsoluteUri);
    }

    [TestMethod]
    public async Task DeleteAsync_AlreadyDeleted_ThrowsWithFieldError()
    {
        _handler.RespondJson("""{"success":false,"errors":{"expense":["does not exist, or has already been deleted"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Expenses.DeleteAsync(51023));

        Assert.AreEqual("expense: does not exist, or has already been deleted", Assert.ContainsSingle(exception.Errors));
        Assert.AreEqual("does not exist, or has already been deleted", Assert.ContainsSingle(exception.FieldErrors["expense"]));
    }

    [TestMethod]
    public async Task UndeleteAsync_PostsToTheExpense()
    {
        _handler.RespondJson("""{"success":true}""");

        await _client.Expenses.UndeleteAsync(51023);

        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/undelete_expense/51023", Assert.ContainsSingle(_handler.Requests).Uri.AbsoluteUri);
    }

    [TestMethod]
    public async Task UndeleteAsync_SuccessFalse_Throws()
    {
        _handler.RespondJson("""{"success":false}""");

        await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Expenses.UndeleteAsync(51023));
    }
}
