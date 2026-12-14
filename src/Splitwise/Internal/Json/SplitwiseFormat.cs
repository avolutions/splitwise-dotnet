using System.Globalization;

namespace Splitwise.Internal.Json;

/// <summary>
/// Parses and formats the text representations the Splitwise API uses, always with the invariant culture,
/// so results never depend on the machine's culture settings.
/// </summary>
internal static class SplitwiseFormat
{
    /// <summary>
    /// Parses a money amount such as <c>"25"</c>, <c>"25.0"</c> or <c>"-3.50"</c>.
    /// </summary>
    /// <exception cref="FormatException">The text is not a plain decimal number.</exception>
    public static decimal ParseDecimal(string text) =>
        TryParseDecimal(text, out var value)
            ? value
            : throw new FormatException($"'{text}' is not a valid decimal amount.");

    public static bool TryParseDecimal(string? text, out decimal value) =>
        decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);

    /// <summary>
    /// Formats a money amount with exactly two decimal places, for example <c>"25.00"</c>. Rounds half away from zero.
    /// </summary>
    public static string FormatDecimal(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>
    /// Parses an ISO 8601 timestamp such as <c>"2012-05-02T13:00:00Z"</c>. A value without an offset is taken as UTC.
    /// </summary>
    /// <exception cref="FormatException">The text is not a valid timestamp.</exception>
    public static DateTimeOffset ParseDateTime(string text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var value)
            ? value
            : throw new FormatException($"'{text}' is not a valid date and time.");

    /// <summary>
    /// Parses an ISO 8601 timestamp like <see cref="ParseDateTime"/>, or returns null for a missing or invalid value.
    /// For optional fields, where a bad value should not make the whole response unreadable.
    /// </summary>
    public static DateTimeOffset? TryParseDateTime(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var value)
            ? value
            : null;

    /// <summary>
    /// Formats a timestamp as UTC ISO 8601 without fractions, for example <c>"2012-05-02T13:00:00Z"</c>.
    /// </summary>
    public static string FormatDateTime(DateTimeOffset value) =>
        value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
