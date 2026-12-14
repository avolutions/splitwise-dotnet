using System.Net;
using System.Text.Json;
using Splitwise.Models;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class ExpenseWriteTests : IDisposable
{
    private const string CreatedJson = """{"expenses":[{"id":51023,"description":"Brunch","cost":"25.0","currency_code":"EUR"}],"errors":{}}""";

    private readonly FakeHttpMessageHandler _handler = new();
    private readonly SplitwiseClient _client;

    public ExpenseWriteTests() =>
        _client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key", MaxRetries = 0 }, _handler);

    public void Dispose()
    {
        _client.Dispose();
        _handler.Dispose();
    }

    private Dictionary<string, JsonElement> SentBody()
    {
        using var document = JsonDocument.Parse(Assert.ContainsSingle(_handler.Requests).Body!);
        return document.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
    }

    [TestMethod]
    public async Task CreateAsync_SplitEqually_SendsGroupAndFlag()
    {
        _handler.RespondJson(CreatedJson);

        var expense = await _client.Expenses.CreateAsync(ExpenseRequest.SplitEqually(391, 25m, "Brunch"));

        var request = Assert.ContainsSingle(_handler.Requests);
        Assert.AreEqual(HttpMethod.Post, request.Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/create_expense", request.Uri.AbsoluteUri);
        StringAssert.StartsWith(request.Header("Content-Type"), "application/json");
        var body = SentBody();
        CollectionAssert.AreEquivalent(new List<string> { "cost", "description", "group_id", "split_equally" }, body.Keys.ToList());
        Assert.AreEqual("25.00", body["cost"].GetString());
        Assert.AreEqual("Brunch", body["description"].GetString());
        Assert.AreEqual(391L, body["group_id"].GetInt64());
        Assert.IsTrue(body["split_equally"].GetBoolean());
        Assert.AreEqual(51023L, expense.Id);
        Assert.AreEqual(25m, expense.Cost);
    }

    [TestMethod]
    public async Task CreateAsync_WithOptionalFields_SendsThem()
    {
        _handler.RespondJson(CreatedJson);

        await _client.Expenses.CreateAsync(ExpenseRequest.SplitEqually(391, 25m, "Brunch") with
        {
            CurrencyCode = "EUR",
            Date = new DateTimeOffset(2024, 5, 2, 15, 0, 0, TimeSpan.FromHours(2)),
            Details = "Eggs",
            CategoryId = 15,
            RepeatInterval = RepeatInterval.Monthly,
        });

        var body = SentBody();
        Assert.AreEqual("EUR", body["currency_code"].GetString());
        Assert.AreEqual("2024-05-02T13:00:00Z", body["date"].GetString());
        Assert.AreEqual("Eggs", body["details"].GetString());
        Assert.AreEqual(15L, body["category_id"].GetInt64());
        Assert.AreEqual("monthly", body["repeat_interval"].GetString());
    }

    [TestMethod]
    public async Task CreateAsync_ByShares_SendsFlattenedShares()
    {
        _handler.RespondJson(CreatedJson);

        await _client.Expenses.CreateAsync(ExpenseRequest.ByShares(
            25m,
            "Brunch",
            [
                ExpenseShareRequest.ById(54123, 25m, 13.55m),
                ExpenseShareRequest.ByEmail("neu@example.com", "Neu", "Yewzer", 0m, 11.45m),
            ]));

        var body = SentBody();
        CollectionAssert.AreEquivalent(
            new List<string>
            {
                "cost", "description", "group_id",
                "users__0__user_id", "users__0__paid_share", "users__0__owed_share",
                "users__1__first_name", "users__1__last_name", "users__1__email", "users__1__paid_share", "users__1__owed_share",
            },
            body.Keys.ToList());
        Assert.AreEqual(0L, body["group_id"].GetInt64());
        Assert.AreEqual(54123L, body["users__0__user_id"].GetInt64());
        Assert.AreEqual("25.00", body["users__0__paid_share"].GetString());
        Assert.AreEqual("13.55", body["users__0__owed_share"].GetString());
        Assert.AreEqual("Neu", body["users__1__first_name"].GetString());
        Assert.AreEqual("Yewzer", body["users__1__last_name"].GetString());
        Assert.AreEqual("neu@example.com", body["users__1__email"].GetString());
        Assert.AreEqual("0.00", body["users__1__paid_share"].GetString());
        Assert.AreEqual("11.45", body["users__1__owed_share"].GetString());
    }

    [TestMethod]
    public async Task CreateAsync_WithErrorsInA200Response_Throws()
    {
        _handler.RespondJson("""{"expenses":[],"errors":{"base":["You must select a group"],"cost":["must be a number"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(
            () => _client.Expenses.CreateAsync(ExpenseRequest.SplitEqually(1, 5m, "x")));

        Assert.AreEqual(HttpStatusCode.OK, exception.StatusCode);
        CollectionAssert.AreEqual(new List<string> { "You must select a group", "cost: must be a number" }, exception.Errors.ToList());
    }

    [TestMethod]
    public async Task CreateAsync_BadRequest_Throws()
    {
        _handler.Respond(HttpStatusCode.BadRequest, """{"errors":{"base":["Unrecognized parameter `bad_parameter`"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(
            () => _client.Expenses.CreateAsync(ExpenseRequest.SplitEqually(1, 5m, "x")));

        Assert.AreEqual(HttpStatusCode.BadRequest, exception.StatusCode);
    }

    [TestMethod]
    [DataRow("""{"expenses":[],"errors":{}}""", "'expenses'")]
    [DataRow("""{"expenses":[{"id":1},{"id":2}],"errors":{}}""", "2 expenses")]
    public async Task CreateAsync_WithoutExactlyOneExpense_Throws(string json, string expectedMessagePart)
    {
        _handler.RespondJson(json);

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(
            () => _client.Expenses.CreateAsync(ExpenseRequest.SplitEqually(1, 5m, "x")));

        StringAssert.Contains(exception.Message, expectedMessagePart);
    }

    [TestMethod]
    public async Task CreateAsync_UnknownRepeatInterval_ThrowsBeforeSending()
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _client.Expenses.CreateAsync(
            ExpenseRequest.SplitEqually(1, 5m, "x") with { RepeatInterval = RepeatInterval.Unknown }));

        Assert.IsEmpty(_handler.Requests);
    }

    [TestMethod]
    public async Task UpdateAsync_SendsOnlyTheChanges()
    {
        _handler.RespondJson(CreatedJson);

        var expense = await _client.Expenses.UpdateAsync(51023, new ExpenseUpdate { Description = "Late brunch", Cost = 30.5m });

        var request = Assert.ContainsSingle(_handler.Requests);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/update_expense/51023", request.Uri.AbsoluteUri);
        var body = SentBody();
        CollectionAssert.AreEquivalent(new List<string> { "cost", "description" }, body.Keys.ToList());
        Assert.AreEqual("30.50", body["cost"].GetString());
        Assert.AreEqual("Late brunch", body["description"].GetString());
        Assert.AreEqual(51023L, expense.Id);
    }

    [TestMethod]
    public async Task UpdateAsync_WithShares_ReplacesThemAll()
    {
        _handler.RespondJson(CreatedJson);

        await _client.Expenses.UpdateAsync(51023, new ExpenseUpdate
        {
            Shares = ExpenseShareRequest.SplitEvenly(10m, 1, [1, 2, 3]),
            GroupId = 0,
        });

        var body = SentBody();
        Assert.AreEqual(0L, body["group_id"].GetInt64());
        Assert.AreEqual("10.00", body["users__0__paid_share"].GetString());
        Assert.AreEqual("3.34", body["users__0__owed_share"].GetString());
        Assert.AreEqual("3.33", body["users__1__owed_share"].GetString());
        Assert.AreEqual("3.33", body["users__2__owed_share"].GetString());
        Assert.IsFalse(body.ContainsKey("cost"));
    }

    [TestMethod]
    public async Task UpdateAsync_InvalidUpdates_ThrowBeforeSending()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => _client.Expenses.UpdateAsync(1, null!));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _client.Expenses.UpdateAsync(1, new ExpenseUpdate()));
        await Assert.ThrowsAsync<ArgumentException>(() => _client.Expenses.UpdateAsync(1, new ExpenseUpdate { Cost = 0m }));
        await Assert.ThrowsAsync<ArgumentException>(() => _client.Expenses.UpdateAsync(1, new ExpenseUpdate { Cost = 1.005m }));
        await Assert.ThrowsAsync<ArgumentException>(() => _client.Expenses.UpdateAsync(1, new ExpenseUpdate { Description = " " }));
        await Assert.ThrowsAsync<ArgumentException>(() => _client.Expenses.UpdateAsync(1, new ExpenseUpdate { GroupId = -1 }));
        await Assert.ThrowsAsync<ArgumentException>(() => _client.Expenses.UpdateAsync(1, new ExpenseUpdate { Shares = [] }));
        await Assert.ThrowsAsync<ArgumentException>(() => _client.Expenses.UpdateAsync(1, new ExpenseUpdate
        {
            Cost = 20m,
            Shares = ExpenseShareRequest.SplitEvenly(10m, 1, [1, 2]),
        }));
        await Assert.ThrowsAsync<ArgumentException>(() => _client.Expenses.UpdateAsync(1, new ExpenseUpdate
        {
            Shares = [ExpenseShareRequest.ById(1, 10m, 5m)],
        }));

        Assert.IsEmpty(_handler.Requests);
    }

    [TestMethod]
    public async Task UpdateAsync_WithErrors_Throws()
    {
        _handler.RespondJson("""{"expenses":[],"errors":{"base":["You do not have permission to edit this expense"]}}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(
            () => _client.Expenses.UpdateAsync(1, new ExpenseUpdate { Details = "x" }));

        Assert.AreEqual("You do not have permission to edit this expense", Assert.ContainsSingle(exception.Errors));
    }

    [TestMethod]
    public async Task WriteCalls_AreNeverRetried()
    {
        using var client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key", MaxRetries = 3 }, _handler);
        _handler.Respond(HttpStatusCode.ServiceUnavailable);

        await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => client.Expenses.CreateAsync(ExpenseRequest.SplitEqually(1, 5m, "x")));

        Assert.ContainsSingle(_handler.Requests);
    }
}

[TestClass]
public sealed class ExpenseRequestTests
{
    [TestMethod]
    [DataRow(0, "x")]
    [DataRow(-5, "x")]
    public void SplitEqually_InvalidCost_Throws(int cost, string description)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ExpenseRequest.SplitEqually(1, cost, description));
    }

    [TestMethod]
    public void SplitEqually_ValidatesEveryArgument()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ExpenseRequest.SplitEqually(0, 5m, "x"));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ExpenseRequest.SplitEqually(1, 5.001m, "x"));
        Assert.ThrowsExactly<ArgumentException>(() => ExpenseRequest.SplitEqually(1, 5m, ""));
    }

    [TestMethod]
    public void ByShares_SharesMustAddUpToTheCost()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(() => ExpenseRequest.ByShares(
            25m, "Brunch", [ExpenseShareRequest.ById(1, 25m, 10m), ExpenseShareRequest.ById(2, 0m, 10m)]));

        StringAssert.Contains(exception.Message, "owed shares to 20");
    }

    [TestMethod]
    public void ByShares_ValidatesShares()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => ExpenseRequest.ByShares(5m, "x", null!));
        Assert.ThrowsExactly<ArgumentException>(() => ExpenseRequest.ByShares(5m, "x", []));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExpenseRequest.ByShares(5m, "x", [null!]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ExpenseRequest.ByShares(5m, "x", [ExpenseShareRequest.ById(1, 5m, 5m)], groupId: -1));
    }

    [TestMethod]
    public void ByShares_CopiesTheShares()
    {
        var shares = new List<ExpenseShareRequest> { ExpenseShareRequest.ById(1, 5m, 5m) };

        var request = ExpenseRequest.ByShares(5m, "x", shares);
        shares.Add(ExpenseShareRequest.ById(2, 1m, 1m));

        Assert.ContainsSingle(request.Shares);
    }

    [TestMethod]
    public void ShareFactories_ValidateAmountsAndNames()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ExpenseShareRequest.ById(1, -1m, 0m));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ExpenseShareRequest.ById(1, 0m, 0.333m));
        Assert.ThrowsExactly<ArgumentException>(() => ExpenseShareRequest.ByEmail("", "A", "B", 0m, 0m));
        Assert.ThrowsExactly<ArgumentException>(() => ExpenseShareRequest.ByEmail("a@example.com", "A", " ", 0m, 0m));
    }

    [TestMethod]
    public void SplitEvenly_GivesLeftoverCentsToTheFirstUsers()
    {
        var shares = ExpenseShareRequest.SplitEvenly(10m, 2, [1, 2, 3]);

        CollectionAssert.AreEqual(new List<decimal> { 3.34m, 3.33m, 3.33m }, shares.Select(s => s.OwedShare).ToList());
        CollectionAssert.AreEqual(new List<decimal> { 0m, 10m, 0m }, shares.Select(s => s.PaidShare).ToList());
        CollectionAssert.AreEqual(new List<long?> { 1, 2, 3 }, shares.Select(s => s.UserId).ToList());
    }

    [TestMethod]
    [DataRow("0.01", 3)]
    [DataRow("100.00", 7)]
    [DataRow("99.99", 4)]
    [DataRow("1234.57", 9)]
    public void SplitEvenly_AlwaysAddsUpExactly(string cost, int users)
    {
        var total = decimal.Parse(cost, System.Globalization.CultureInfo.InvariantCulture);

        var shares = ExpenseShareRequest.SplitEvenly(total, 1, Enumerable.Range(1, users).Select(i => (long)i).ToList());

        Assert.AreEqual(total, shares.Sum(s => s.OwedShare));
        Assert.AreEqual(total, shares.Sum(s => s.PaidShare));
        Assert.IsTrue(shares.Max(s => s.OwedShare) - shares.Min(s => s.OwedShare) <= 0.01m);
        _ = ExpenseRequest.ByShares(total, "x", shares);
    }

    [TestMethod]
    public void SplitEvenly_PayerOutsideTheSplit_IsAddedFirstOwingNothing()
    {
        var shares = ExpenseShareRequest.SplitEvenly(9m, 99, [1, 2, 3]);

        Assert.HasCount(4, shares);
        Assert.AreEqual(99L, shares[0].UserId);
        Assert.AreEqual(9m, shares[0].PaidShare);
        Assert.AreEqual(0m, shares[0].OwedShare);
        Assert.IsTrue(shares.Skip(1).All(s => s.OwedShare == 3m && s.PaidShare == 0m));
    }

    [TestMethod]
    public void SplitEvenly_ValidatesArguments()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => ExpenseShareRequest.SplitEvenly(5m, 1, null!));
        Assert.ThrowsExactly<ArgumentException>(() => ExpenseShareRequest.SplitEvenly(5m, 1, []));
        Assert.ThrowsExactly<ArgumentException>(() => ExpenseShareRequest.SplitEvenly(5m, 1, [1, 1]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ExpenseShareRequest.SplitEvenly(0m, 1, [1]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ExpenseShareRequest.SplitEvenly(1.001m, 1, [1]));
    }
}
