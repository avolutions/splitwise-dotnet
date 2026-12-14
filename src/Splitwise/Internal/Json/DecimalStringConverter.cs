using System.Text.Json;
using System.Text.Json.Serialization;

namespace Splitwise.Internal.Json;

/// <summary>
/// Reads money amounts sent as strings (<c>"25.00"</c>) or numbers, and writes them as strings with two decimal
/// places, which is what the Splitwise API expects.
/// </summary>
internal sealed class DecimalStringConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.Number => reader.GetDecimal(),
            JsonTokenType.String when SplitwiseFormat.TryParseDecimal(reader.GetString(), out var value) => value,
            _ => throw new JsonException($"Expected a decimal amount as a string or number, got {reader.TokenType}."),
        };

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
        writer.WriteStringValue(SplitwiseFormat.FormatDecimal(value));
}
