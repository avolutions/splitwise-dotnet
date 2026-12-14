using Splitwise.Models;
using Splitwise.Tests.Fakes;

namespace Splitwise.Tests;

[TestClass]
public sealed class NotificationsClientTests : IDisposable
{
    private readonly FakeHttpMessageHandler _handler = new();
    private readonly SplitwiseClient _client;

    public NotificationsClientTests() =>
        _client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key", MaxRetries = 0 }, _handler);

    public void Dispose()
    {
        _client.Dispose();
        _handler.Dispose();
    }

    [TestMethod]
    public async Task ListAsync_WithoutFilters_SendsNoQuery()
    {
        _handler.RespondJson("""{"notifications":[]}""");

        var notifications = await _client.Notifications.ListAsync();

        var request = Assert.ContainsSingle(_handler.Requests);
        Assert.AreEqual(HttpMethod.Get, request.Method);
        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_notifications", request.Uri.AbsoluteUri);
        Assert.IsEmpty(notifications);
    }

    [TestMethod]
    public async Task ListAsync_SendsUpdatedAfterInUtcAndLimit()
    {
        _handler.RespondJson("""{"notifications":[]}""");

        await _client.Notifications.ListAsync(new DateTimeOffset(2020, 7, 28, 22, 46, 0, TimeSpan.FromHours(2)), 20);

        Assert.AreEqual(
            "https://secure.splitwise.com/api/v3.0/get_notifications?updated_after=2020-07-28T20%3A46%3A00Z&limit=20",
            Assert.ContainsSingle(_handler.Requests).Uri.AbsoluteUri);
    }

    [TestMethod]
    public async Task ListAsync_NegativeLimit_ThrowsBeforeSending()
    {
        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() => _client.Notifications.ListAsync(limit: -1));

        Assert.IsEmpty(_handler.Requests);
    }

    [TestMethod]
    public async Task ListAsync_MapsEveryField()
    {
        _handler.RespondJson("""
            {"notifications":[{
              "id": 32514315,
              "type": 0,
              "created_at": "2019-08-24T14:15:22Z",
              "created_by": 2,
              "source": { "type": "Expense", "id": 865077, "url": null },
              "image_url": "https://s3.amazonaws.com/splitwise/uploads/notifications/v2/0-venmo.png",
              "image_shape": "square",
              "content": "<strong>You</strong> paid <strong>Jon H.</strong>."
            }]}
            """);

        var notification = Assert.ContainsSingle(await _client.Notifications.ListAsync());

        Assert.AreEqual(32514315L, notification.Id);
        Assert.AreEqual(NotificationType.ExpenseAdded, notification.Type);
        Assert.AreEqual(0, notification.RawType);
        Assert.AreEqual(new DateTimeOffset(2019, 8, 24, 14, 15, 22, TimeSpan.Zero), notification.CreatedAt);
        Assert.AreEqual(2L, notification.CreatedBy);
        Assert.AreEqual(new NotificationSource { Type = "Expense", Id = 865077 }, notification.Source);
        Assert.AreEqual(new Uri("https://s3.amazonaws.com/splitwise/uploads/notifications/v2/0-venmo.png"), notification.ImageUrl);
        Assert.AreEqual(NotificationImageShape.Square, notification.ImageShape);
        Assert.AreEqual("<strong>You</strong> paid <strong>Jon H.</strong>.", notification.Content);
    }

    [TestMethod]
    [DataRow(0, NotificationType.ExpenseAdded)]
    [DataRow(3, NotificationType.CommentAdded)]
    [DataRow(10, NotificationType.News)]
    [DataRow(15, NotificationType.FriendCurrencyConversion)]
    [DataRow(16, NotificationType.Unknown)]
    [DataRow(-1, NotificationType.Unknown)]
    public async Task ListAsync_MapsTypeAndKeepsTheRawNumber(int value, NotificationType expected)
    {
        _handler.RespondJson($$$"""{"notifications":[{"id":1,"type":{{{value}}}}]}""");

        var notification = Assert.ContainsSingle(await _client.Notifications.ListAsync());

        Assert.AreEqual(expected, notification.Type);
        Assert.AreEqual(value, notification.RawType);
    }

    [TestMethod]
    public async Task ListAsync_WithOnlyTheId_UsesDefaults()
    {
        _handler.RespondJson("""{"notifications":[{"id":1,"source":null}]}""");

        var notification = Assert.ContainsSingle(await _client.Notifications.ListAsync());

        Assert.AreEqual(NotificationType.Unknown, notification.Type);
        Assert.AreEqual(-1, notification.RawType);
        Assert.IsNull(notification.Source);
        Assert.AreEqual(NotificationImageShape.Unknown, notification.ImageShape);
        Assert.AreEqual("", notification.Content);
    }

    [TestMethod]
    public async Task ListAsync_NewsWithUrl_MapsTheLink()
    {
        _handler.RespondJson("""{"notifications":[{"id":1,"type":10,"image_shape":"circle","source":{"type":"News","id":3,"url":"https://blog.splitwise.com/x"}}]}""");

        var notification = Assert.ContainsSingle(await _client.Notifications.ListAsync());

        Assert.AreEqual(new Uri("https://blog.splitwise.com/x"), notification.Source!.Url);
        Assert.AreEqual(NotificationImageShape.Circle, notification.ImageShape);
    }
}

[TestClass]
public sealed class OtherClientTests : IDisposable
{
    private readonly FakeHttpMessageHandler _handler = new();
    private readonly SplitwiseClient _client;

    public OtherClientTests() =>
        _client = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = "key", MaxRetries = 0 }, _handler);

    public void Dispose()
    {
        _client.Dispose();
        _handler.Dispose();
    }

    [TestMethod]
    public async Task GetCurrenciesAsync_MapsCurrencies()
    {
        _handler.RespondJson("""{"currencies":[{"currency_code":"BRL","unit":"R$"},{"currency_code":"BTC","unit":"฿"}]}""");

        var currencies = await _client.Other.GetCurrenciesAsync();

        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_currencies", Assert.ContainsSingle(_handler.Requests).Uri.AbsoluteUri);
        CollectionAssert.AreEqual(
            new List<Currency> { new() { CurrencyCode = "BRL", Unit = "R$" }, new() { CurrencyCode = "BTC", Unit = "฿" } },
            currencies.ToList());
    }

    [TestMethod]
    public async Task GetCurrenciesAsync_WithoutCode_Throws()
    {
        _handler.RespondJson("""{"currencies":[{"unit":"R$"}]}""");

        var exception = await Assert.ThrowsExactlyAsync<SplitwiseApiException>(() => _client.Other.GetCurrenciesAsync());

        StringAssert.Contains(exception.Message, "'currency_code'");
    }

    [TestMethod]
    public async Task GetCategoriesAsync_MapsCategoriesWithSubcategories()
    {
        _handler.RespondJson("""
            {"categories":[{
              "id": 1,
              "name": "Utilities",
              "icon": "https://example.com/utilities.png",
              "icon_types": {
                "slim": { "small": "https://example.com/slim-s.png", "large": "https://example.com/slim-l.png" },
                "square": { "large": "https://example.com/sq-l.png", "xlarge": "https://example.com/sq-xl.png" }
              },
              "subcategories": [
                { "id": 48, "name": "Cleaning", "icon": "https://example.com/cleaning.png" },
                { "id": 18, "name": "Other" }
              ]
            }]}
            """);

        var categories = await _client.Other.GetCategoriesAsync();

        Assert.AreEqual("https://secure.splitwise.com/api/v3.0/get_categories", Assert.ContainsSingle(_handler.Requests).Uri.AbsoluteUri);
        var utilities = Assert.ContainsSingle(categories);
        Assert.AreEqual(1L, utilities.Id);
        Assert.AreEqual("Utilities", utilities.Name);
        Assert.AreEqual(new Uri("https://example.com/utilities.png"), utilities.Icon);
        Assert.AreEqual(
            new CategoryIcons
            {
                SlimSmall = new Uri("https://example.com/slim-s.png"),
                SlimLarge = new Uri("https://example.com/slim-l.png"),
                SquareLarge = new Uri("https://example.com/sq-l.png"),
                SquareXLarge = new Uri("https://example.com/sq-xl.png"),
            },
            utilities.IconTypes);
        Assert.HasCount(2, utilities.Subcategories);
        Assert.AreEqual(48L, utilities.Subcategories[0].Id);
        Assert.AreEqual("Cleaning", utilities.Subcategories[0].Name);
        Assert.IsEmpty(utilities.Subcategories[0].Subcategories);
        Assert.IsNull(utilities.Subcategories[1].Icon);
        Assert.IsNull(utilities.Subcategories[1].IconTypes);
    }

    [TestMethod]
    public async Task GetCategoriesAsync_WithoutCategories_ReturnsAnEmptyList()
    {
        _handler.RespondJson("{}");

        Assert.IsEmpty(await _client.Other.GetCategoriesAsync());
    }
}
