using Splitwise.Models;

namespace Splitwise.IntegrationTests;

/// <summary>
/// Calls every reading endpoint of the live API. Nothing is changed, except that <c>update_user</c> sends your own
/// first name back unchanged.
/// </summary>
[TestClass]
public sealed class ReadOnlyTests
{
    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestMethod]
    public async Task Users_GetCurrentAndGetById_ReturnTheSameUser()
    {
        var me = await LiveApi.Client.Users.GetCurrentAsync(Token);
        var byId = await LiveApi.Client.Users.GetAsync(me.Id, Token);

        Assert.IsGreaterThan(0, me.Id);
        Assert.IsFalse(string.IsNullOrEmpty(me.Email), "The current user has an email address.");
        Assert.AreEqual(me.Id, byId.Id);
        Assert.AreEqual(me.FirstName, byId.FirstName);
    }

    [TestMethod]
    public async Task Users_UpdateWithTheSameName_ReturnsTheUser()
    {
        var me = await LiveApi.Client.Users.GetCurrentAsync(Token);

        var updated = await LiveApi.Client.Users.UpdateAsync(me.Id, new UpdateUserRequest { FirstName = me.FirstName }, Token);

        Assert.AreEqual(me.Id, updated.Id);
        Assert.AreEqual(me.FirstName, updated.FirstName);
    }

    [TestMethod]
    public async Task Groups_ListAndGet()
    {
        var groups = await LiveApi.Client.Groups.ListAsync(Token);
        TestContext.WriteLine($"{groups.Count} groups");

        var group = groups.FirstOrDefault(g => g.Id != 0);
        if (group is null)
        {
            Assert.Inconclusive("The account has no group to read.");
        }
        var byId = await LiveApi.Client.Groups.GetAsync(group.Id, Token);
        Assert.AreEqual(group.Id, byId.Id);
        Assert.AreEqual(group.Name, byId.Name);
        Assert.IsNotEmpty(byId.Members);
    }

    [TestMethod]
    public async Task Friends_ListAndGet()
    {
        var friends = await LiveApi.Client.Friends.ListAsync(Token);
        TestContext.WriteLine($"{friends.Count} friends");

        if (friends.Count == 0)
        {
            Assert.Inconclusive("The account has no friend to read.");
        }
        var byId = await LiveApi.Client.Friends.GetAsync(friends[0].Id, Token);
        Assert.AreEqual(friends[0].Id, byId.Id);
    }

    [TestMethod]
    public async Task Expenses_ListRespectsTheLimit()
    {
        var expenses = await LiveApi.Client.Expenses.ListAsync(new ExpenseQuery { Limit = 3 }, Token);

        Assert.IsLessThanOrEqualTo(3, expenses.Count);
        foreach (var expense in expenses)
        {
            var byId = await LiveApi.Client.Expenses.GetAsync(expense.Id, Token);
            Assert.AreEqual(expense.Id, byId.Id);
            Assert.AreEqual(expense.Cost, byId.Cost);
        }
    }

    [TestMethod]
    public async Task Expenses_PagingGivesTheSameExpensesAsOneList()
    {
        var oneList = await LiveApi.Client.Expenses.ListAsync(new ExpenseQuery { Limit = 4 }, Token);

        var paged = await LiveApi.Client.Expenses.ListAllAsync(new ExpenseQuery { Limit = 2 }, Token).Take(4).ToListAsync(Token);

        CollectionAssert.AreEqual(oneList.Select(e => e.Id).ToList(), paged.Select(e => e.Id).ToList());
    }

    [TestMethod]
    public async Task Expenses_ListAllWithTheDefaultPageSize()
    {
        var first = await LiveApi.Client.Expenses.ListAllAsync(cancellationToken: Token).Take(1).ToListAsync(Token);

        TestContext.WriteLine(first.Count == 0 ? "No expenses" : $"Latest expense {first[0].Id}");
    }

    [TestMethod]
    public async Task Notifications_List()
    {
        var notifications = await LiveApi.Client.Notifications.ListAsync(limit: 5, cancellationToken: Token);

        Assert.IsLessThanOrEqualTo(5, notifications.Count);
        foreach (var notification in notifications.Where(n => n.Type == NotificationType.Unknown))
        {
            TestContext.WriteLine($"Unknown notification type {notification.RawType}");
        }
    }

    [TestMethod]
    public async Task Other_CurrenciesAndCategories()
    {
        var currencies = await LiveApi.Client.Other.GetCurrenciesAsync(Token);
        var categories = await LiveApi.Client.Other.GetCategoriesAsync(Token);

        Assert.IsTrue(currencies.Any(c => c.CurrencyCode == "EUR"));
        Assert.IsTrue(currencies.Any(c => c.CurrencyCode == "USD"));
        Assert.IsNotEmpty(categories);
        Assert.IsTrue(categories.Any(c => c.Subcategories.Count > 0));
    }

    [TestMethod]
    public async Task UnknownExpense_Throws()
    {
        var client = LiveApi.Client;

        // Splitwise answers 403, not 404, for an expense that does not exist.
        await Assert.ThrowsExactlyAsync<SplitwiseForbiddenException>(() => client.Expenses.GetAsync(1, Token));
    }

    [TestMethod]
    public async Task InvalidApiKey_ThrowsAuthenticationException()
    {
        _ = LiveApi.Client; // skip without a key, like the other tests
        using var client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "not-a-valid-key", MaxRetries = 0 });

        await Assert.ThrowsExactlyAsync<SplitwiseAuthenticationException>(() => client.Users.GetCurrentAsync(Token));
    }
}
