using Splitwise.Internal.Json;
using Splitwise.Models;

namespace Splitwise.Internal.Mapping;

/// <summary>
/// Maps money amounts, which Splitwise sends as strings such as <c>"-5.02"</c>.
/// </summary>
internal static class BalanceMapper
{
    public static Balance ToModel(string? currencyCode, string? amount, string objectName) => new()
    {
        CurrencyCode = currencyCode ?? "",
        Amount = ToAmount(amount, objectName),
    };

    /// <summary>A missing amount is 0; one that is not a number makes the response unreadable.</summary>
    public static decimal ToAmount(string? text, string objectName) =>
        text is null ? 0m
        : SplitwiseFormat.TryParseDecimal(text, out var amount) ? amount
        : throw MappingErrors.Invalid(objectName, "amount", text);
}
