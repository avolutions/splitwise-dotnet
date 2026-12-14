using Splitwise.Models;

namespace Splitwise.IntegrationTests;

/// <summary>
/// Creates a test group, writes an expense and a comment in it, and deletes everything again.
/// </summary>
[TestClass]
public sealed class RoundTripTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task GroupExpenseAndComment_CreateUpdateDeleteAndRestore()
    {
        var client = LiveApi.Client;
        var token = TestContext.CancellationToken;
        var me = await client.Users.GetCurrentAsync(token);
        var currency = me.DefaultCurrency ?? "USD";

        var group = await client.Groups.CreateAsync(
            new CreateGroupRequest { Name = $"splitwise-dotnet test {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss}", GroupType = GroupType.Other },
            token);
        var groupDeleted = false;
        TestContext.WriteLine($"Created group {group.Id}");
        try
        {
            Assert.IsTrue(group.Members.Any(m => m.Id == me.Id), "The creator is a member.");

            // Group delete and restore.
            await client.Groups.DeleteAsync(group.Id, token);
            await client.Groups.UndeleteAsync(group.Id, token);

            // Expense: create, read, update.
            var created = await client.Expenses.CreateAsync(
                ExpenseRequest.SplitEqually(group.Id, 12.34m, "Integration test") with { CurrencyCode = currency },
                token);
            Assert.AreEqual(12.34m, created.Cost);
            Assert.AreEqual("Integration test", created.Description);
            Assert.AreEqual(group.Id, created.GroupId);

            // A new cost needs new shares: Splitwise does not split it again by itself.
            var updated = await client.Expenses.UpdateAsync(
                created.Id,
                new ExpenseUpdate
                {
                    Description = "Integration test, updated",
                    Cost = 20m,
                    Shares = ExpenseShareRequest.SplitEvenly(20m, me.Id, [me.Id]),
                },
                token);
            Assert.AreEqual(created.Id, updated.Id);
            Assert.AreEqual("Integration test, updated", updated.Description);
            Assert.AreEqual(20m, updated.Cost);

            var listed = await client.Expenses.ListAsync(new ExpenseQuery { GroupId = group.Id }, token);
            Assert.AreEqual(created.Id, Assert.ContainsSingle(listed).Id);

            // Comment: create, list, delete.
            var comment = await client.Comments.CreateAsync(created.Id, "Integration test comment", token);
            Assert.AreEqual("Integration test comment", comment.Content);
            Assert.IsTrue((await client.Comments.ListAsync(created.Id, token)).Any(c => c.Id == comment.Id));
            var deletedComment = await client.Comments.DeleteAsync(comment.Id, token);
            Assert.AreEqual(comment.Id, deletedComment.Id);

            // Expense delete and restore.
            await client.Expenses.DeleteAsync(created.Id, token);
            Assert.IsNotNull((await client.Expenses.GetAsync(created.Id, token)).DeletedAt);
            await client.Expenses.UndeleteAsync(created.Id, token);
            Assert.IsNull((await client.Expenses.GetAsync(created.Id, token)).DeletedAt);

            await client.Expenses.DeleteAsync(created.Id, token);
            await client.Groups.DeleteAsync(group.Id, token);
            groupDeleted = true;
        }
        finally
        {
            if (!groupDeleted)
            {
                try
                {
                    await client.Groups.DeleteAsync(group.Id, CancellationToken.None);
                }
                catch (SplitwiseApiException exception)
                {
                    TestContext.WriteLine($"Could not delete test group {group.Id}: {exception.Message}");
                }
            }
        }
    }
}
