using System.Text.Json;
using System.Text.Json.Serialization;

namespace Splitwise.Internal.Json;

/// <summary>
/// Reads Splitwise timestamps (ISO 8601, for example <c>"2012-05-02T13:00:00Z"</c>; without an offset they are
/// taken as UTC) and writes them as UTC ISO 8601 without fractions.
/// </summary>
internal sealed class DateTimeOffsetConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"Expected a date and time as a string, got {reader.TokenType}.");
        }

        try
        {
            return SplitwiseFormat.ParseDateTime(reader.GetString()!);
        }
        catch (FormatException exception)
        {
            throw new JsonException(exception.Message, exception);
        }
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(SplitwiseFormat.FormatDateTime(value));
}
