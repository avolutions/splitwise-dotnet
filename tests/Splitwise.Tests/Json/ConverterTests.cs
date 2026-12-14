using System.Buffers;
using System.Text;
using System.Text.Json;
using Splitwise.Internal.Json;

namespace Splitwise.Tests.Json;

[TestClass]
public sealed class ConverterTests
{
    private static decimal ReadDecimal(string json)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        reader.Read();
        return new DecimalStringConverter().Read(ref reader, typeof(decimal), JsonSerializerOptions.Default);
    }

    private static DateTimeOffset ReadDateTime(string json)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        reader.Read();
        return new DateTimeOffsetConverter().Read(ref reader, typeof(DateTimeOffset), JsonSerializerOptions.Default);
    }

    private static string Write(Action<Utf8JsonWriter> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            write(writer);
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    [TestMethod]
    [DataRow("\"25.00\"", 25.0)]
    [DataRow("\"25\"", 25.0)]
    [DataRow("\"-3.5\"", -3.5)]
    [DataRow("25.5", 25.5)]
    public void DecimalStringConverter_ReadsStringsAndNumbers(string json, double expected)
    {
        Assert.AreEqual((decimal)expected, ReadDecimal(json));
    }

    [TestMethod]
    [DataRow("\"abc\"")]
    [DataRow("\"25,50\"")]
    [DataRow("true")]
    [DataRow("null")]
    public void DecimalStringConverter_RejectsInvalidValues(string json)
    {
        Assert.ThrowsExactly<JsonException>(() => ReadDecimal(json));
    }

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("de-DE")]
    [DataRow("fr-FR")]
    public void DecimalStringConverter_WritesInvariantStringWithTwoDecimals(string culture)
    {
        using var scope = new CultureScope(culture);

        var json = Write(writer => new DecimalStringConverter().Write(writer, 1234.5m, JsonSerializerOptions.Default));

        Assert.AreEqual("\"1234.50\"", json);
    }

    [TestMethod]
    public void DateTimeOffsetConverter_ReadsIso8601()
    {
        Assert.AreEqual(new DateTimeOffset(2012, 5, 2, 13, 0, 0, TimeSpan.Zero), ReadDateTime("\"2012-05-02T13:00:00Z\""));
    }

    [TestMethod]
    [DataRow("\"not a date\"")]
    [DataRow("12345")]
    public void DateTimeOffsetConverter_RejectsInvalidValues(string json)
    {
        Assert.ThrowsExactly<JsonException>(() => ReadDateTime(json));
    }

    [TestMethod]
    public void DateTimeOffsetConverter_WritesUtc()
    {
        var value = new DateTimeOffset(2012, 5, 2, 15, 0, 0, TimeSpan.FromHours(2));

        var json = Write(writer => new DateTimeOffsetConverter().Write(writer, value, JsonSerializerOptions.Default));

        Assert.AreEqual("\"2012-05-02T13:00:00Z\"", json);
    }
}
