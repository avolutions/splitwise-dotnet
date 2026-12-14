using Splitwise.Internal.Json;

namespace Splitwise.Tests.Json;

[TestClass]
public sealed class SplitwiseFormatTests
{
    [TestMethod]
    [DataRow("25", "25")]
    [DataRow("25.0", "25.0")]
    [DataRow("25.00", "25.00")]
    [DataRow("-3.5", "-3.5")]
    [DataRow("0.01", "0.01")]
    public void ParseDecimal_ReadsPlainNumbers(string text, string expected)
    {
        Assert.AreEqual(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), SplitwiseFormat.ParseDecimal(text));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("abc")]
    [DataRow("1,000.00")]
    [DataRow("25,50")]
    [DataRow("1e3")]
    public void ParseDecimal_RejectsOtherFormats(string text)
    {
        Assert.ThrowsExactly<FormatException>(() => SplitwiseFormat.ParseDecimal(text));
    }

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("de-DE")]
    [DataRow("fr-FR")]
    public void DecimalFormatting_IgnoresTheCurrentCulture(string culture)
    {
        using var scope = new CultureScope(culture);

        Assert.AreEqual("1234.50", SplitwiseFormat.FormatDecimal(1234.5m));
        Assert.AreEqual("25.00", SplitwiseFormat.FormatDecimal(25m));
        Assert.AreEqual("-0.10", SplitwiseFormat.FormatDecimal(-0.1m));
        Assert.AreEqual(12.75m, SplitwiseFormat.ParseDecimal("12.75"));
    }

    [TestMethod]
    [DataRow(0.005, "0.01")]
    [DataRow(0.015, "0.02")]
    [DataRow(-0.005, "-0.01")]
    [DataRow(10.004, "10.00")]
    public void FormatDecimal_RoundsHalfAwayFromZero(double value, string expected)
    {
        Assert.AreEqual(expected, SplitwiseFormat.FormatDecimal((decimal)value));
    }

    [TestMethod]
    [DataRow("2012-05-02T13:00:00Z")]
    [DataRow("2012-05-02T15:00:00+02:00")]
    [DataRow("2012-05-02T13:00:00")]
    public void ParseDateTime_ReadsIso8601(string text)
    {
        var expected = new DateTimeOffset(2012, 5, 2, 13, 0, 0, TimeSpan.Zero);

        Assert.AreEqual(expected, SplitwiseFormat.ParseDateTime(text));
    }

    [TestMethod]
    public void ParseDateTime_RejectsInvalidText()
    {
        Assert.ThrowsExactly<FormatException>(() => SplitwiseFormat.ParseDateTime("yesterday"));
    }

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("de-DE")]
    [DataRow("fr-FR")]
    public void FormatDateTime_WritesUtcIso8601(string culture)
    {
        using var scope = new CultureScope(culture);
        var value = new DateTimeOffset(2026, 12, 12, 15, 30, 45, 123, TimeSpan.FromHours(2));

        Assert.AreEqual("2026-12-12T13:30:45Z", SplitwiseFormat.FormatDateTime(value));
    }
}
