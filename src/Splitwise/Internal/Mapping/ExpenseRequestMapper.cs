using System.Text.Json.Nodes;
using Splitwise.Internal.Json;
using Splitwise.Models;

namespace Splitwise.Internal.Mapping;

/// <summary>
/// Builds the bodies of <c>create_expense</c> and <c>update_expense</c>. Amounts are sent as strings with two
/// decimal places, and shares as flattened <c>users__{index}__{property}</c> keys.
/// </summary>
internal static class ExpenseRequestMapper
{
    public static JsonObject ToBody(ExpenseRequest request)
    {
        var body = new JsonObject
        {
            ["cost"] = SplitwiseFormat.FormatDecimal(request.Cost),
            ["description"] = request.Description,
            ["group_id"] = request.GroupId,
        };
        if (request.SplitsEqually)
        {
            body["split_equally"] = true;
        }

        AddOptional(body, request.CurrencyCode, request.Date, request.Details, request.CategoryId, request.RepeatInterval, nameof(request));
        AddShares(body, request.Shares);
        return body;
    }

    public static JsonObject ToBody(ExpenseUpdate update)
    {
        var body = new JsonObject();
        if (update.Cost is { } cost)
        {
            body["cost"] = SplitwiseFormat.FormatDecimal(ExpenseRequest.CheckCost(cost, nameof(update)));
        }
        if (update.Description is { } description)
        {
            body["description"] = ExpenseRequest.CheckDescription(description, nameof(update));
        }
        if (update.GroupId is { } groupId)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(groupId, nameof(update));
            body["group_id"] = groupId;
        }

        AddOptional(body, update.CurrencyCode, update.Date, update.Details, update.CategoryId, update.RepeatInterval, nameof(update));

        if (update.Shares is { } shares)
        {
            ExpenseRequest.CheckShares(shares, update.Cost, nameof(update));
            AddShares(body, shares);
        }

        if (body.Count == 0)
        {
            throw new ArgumentException("The update contains no changes.", nameof(update));
        }
        return body;
    }

    private static void AddOptional(
        JsonObject body,
        string? currencyCode,
        DateTimeOffset? date,
        string? details,
        long? categoryId,
        RepeatInterval? repeatInterval,
        string paramName)
    {
        if (currencyCode is not null)
        {
            body["currency_code"] = currencyCode;
        }
        if (date is { } value)
        {
            body["date"] = SplitwiseFormat.FormatDateTime(value);
        }
        if (details is not null)
        {
            body["details"] = details;
        }
        if (categoryId is { } category)
        {
            body["category_id"] = category;
        }
        if (repeatInterval is { } interval)
        {
            body["repeat_interval"] = ToWire(interval)
                ?? throw new ArgumentException($"Repeat interval {interval} cannot be sent to Splitwise.", paramName);
        }
    }

    private static void AddShares(JsonObject body, IReadOnlyList<ExpenseShareRequest> shares)
    {
        for (var index = 0; index < shares.Count; index++)
        {
            var share = shares[index];
            var prefix = $"users__{index}__";
            if (share.UserId is { } userId)
            {
                body[prefix + "user_id"] = userId;
            }
            else
            {
                body[prefix + "first_name"] = share.FirstName;
                body[prefix + "last_name"] = share.LastName;
                body[prefix + "email"] = share.Email;
            }
            body[prefix + "paid_share"] = SplitwiseFormat.FormatDecimal(share.PaidShare);
            body[prefix + "owed_share"] = SplitwiseFormat.FormatDecimal(share.OwedShare);
        }
    }

    private static string? ToWire(RepeatInterval interval) => interval switch
    {
        RepeatInterval.Never => "never",
        RepeatInterval.Weekly => "weekly",
        RepeatInterval.Fortnightly => "fortnightly",
        RepeatInterval.Monthly => "monthly",
        RepeatInterval.Yearly => "yearly",
        _ => null,
    };
}
