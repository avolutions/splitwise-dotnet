using System.Text.Json;
using Splitwise.Generated;
using Splitwise.Internal.Json;

namespace Splitwise.Tests.Json;

[TestClass]
public sealed class SplitwiseJsonContextTests
{
    // Shaped like a real get_expenses response, including null fields, a field the spec does not know
    // and an enum-like value Splitwise might add later.
    private const string ExpensesJson = """
        {
          "expenses": [
            {
              "id": 3000000001,
              "group_id": null,
              "friendship_id": 4818,
              "description": "Pizza",
              "repeats": false,
              "repeat_interval": "every_lunar_cycle",
              "details": null,
              "payment": false,
              "cost": "42.5",
              "currency_code": "EUR",
              "date": "2026-12-12T18:30:00Z",
              "created_at": "2026-12-12T18:31:05Z",
              "deleted_at": null,
              "created_by": { "id": 2147483648, "first_name": "Ada", "last_name": null },
              "users": [
                { "user_id": 2147483648, "paid_share": "42.50", "owed_share": "21.25", "net_balance": "21.25" },
                { "user_id": 98765, "paid_share": "0.0", "owed_share": "21.25", "net_balance": "-21.25" }
              ],
              "brand_new_field": { "nested": true }
            }
          ]
        }
        """;

    [TestMethod]
    public void GetExpensesResponse_Deserializes()
    {
        var response = JsonSerializer.Deserialize(ExpensesJson, SplitwiseJsonContext.Default.GetExpensesResponse);

        var expense = Assert.ContainsSingle(response!.Expenses!);
        Assert.AreEqual(3000000001L, expense.Id);
        Assert.IsNull(expense.Group_id);
        Assert.AreEqual(4818L, expense.Friendship_id);
        Assert.AreEqual("Pizza", expense.Description);
        Assert.AreEqual("every_lunar_cycle", expense.Repeat_interval);
        Assert.AreEqual("42.5", expense.Cost);
        Assert.AreEqual("EUR", expense.Currency_code);
        Assert.AreEqual(new DateTimeOffset(2026, 12, 12, 18, 30, 0, TimeSpan.Zero), expense.Date);
        Assert.IsNull(expense.Deleted_at);
        Assert.AreEqual(2147483648L, expense.Created_by!.Id);
        Assert.IsNull(expense.Created_by.Last_name);
        Assert.HasCount(2, expense.Users!);
        Assert.AreEqual(2147483648L, expense.Users![0].User_id);
        Assert.AreEqual("21.25", expense.Users[0].Owed_share);
        Assert.IsTrue(expense.AdditionalProperties.ContainsKey("brand_new_field"));
    }

    [TestMethod]
    public void MissingFields_StayNull()
    {
        var response = JsonSerializer.Deserialize("""{"expenses":[{"id":1}]}""", SplitwiseJsonContext.Default.GetExpensesResponse);

        var expense = Assert.ContainsSingle(response!.Expenses!);
        Assert.AreEqual(1L, expense.Id);
        Assert.IsNull(expense.Cost);
        Assert.IsNull(expense.Date);
        Assert.IsNull(expense.Users);
    }

    [TestMethod]
    public void GetCurrentUserResponse_Deserializes()
    {
        const string json = """
            {
              "user": {
                "id": 1,
                "first_name": "Ada",
                "last_name": "Lovelace",
                "email": "ada@example.com",
                "registration_status": "confirmed",
                "picture": { "small": "https://example.com/s.png" },
                "notifications_read": "2026-12-01T08:00:00Z",
                "notifications_count": 3,
                "notifications": { "added_as_friend": true },
                "default_currency": "EUR",
                "locale": "de"
              }
            }
            """;

        var user = JsonSerializer.Deserialize(json, SplitwiseJsonContext.Default.GetCurrentUserResponse)!.User!;

        Assert.AreEqual(1L, user.Id);
        Assert.AreEqual("Lovelace", user.Last_name);
        Assert.AreEqual("confirmed", user.Registration_status);
        Assert.AreEqual(3, user.Notifications_count);
        Assert.IsTrue(user.Notifications!["added_as_friend"]);
        Assert.AreEqual("EUR", user.Default_currency);
    }

    [TestMethod]
    public void RequestDto_SerializesWithJsonNamesAndWithoutNulls()
    {
        var request = new CreateCommentRequest { Expense_id = 5123, Content = "Thanks!" };

        var json = JsonSerializer.Serialize(request, SplitwiseJsonContext.Default.CreateCommentRequest);

        Assert.AreEqual("""{"expense_id":5123,"content":"Thanks!"}""", json);
    }

    [TestMethod]
    public void InvalidDate_ThrowsJsonException()
    {
        Assert.ThrowsExactly<JsonException>(() =>
            JsonSerializer.Deserialize("""{"expenses":[{"date":"soon"}]}""", SplitwiseJsonContext.Default.GetExpensesResponse));
    }
}
