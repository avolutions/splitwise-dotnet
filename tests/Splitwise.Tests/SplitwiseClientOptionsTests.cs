namespace Splitwise.Tests;

[TestClass]
public sealed class SplitwiseClientOptionsTests
{
    [TestMethod]
    public void Defaults_MatchTheDocumentation()
    {
        var options = new SplitwiseClientOptions();

        Assert.AreEqual(new Uri("https://secure.splitwise.com/api/v3.0/"), options.BaseAddress);
        Assert.AreEqual(TimeSpan.FromSeconds(100), options.Timeout);
        Assert.AreEqual(2, options.MaxRetries);
        Assert.IsNull(options.ApiKey);
        Assert.IsNull(options.TokenProvider);
        Assert.IsNull(options.UserAgent);
    }

    [TestMethod]
    public void Validate_WithApiKeyOnly_Succeeds()
    {
        new SplitwiseClientOptions { ApiKey = "key" }.Validate();
    }

    [TestMethod]
    public void Validate_WithTokenProviderOnly_Succeeds()
    {
        new SplitwiseClientOptions { TokenProvider = new StaticTokenProvider("token") }.Validate();
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void Validate_WithoutAuthentication_Throws(string? apiKey)
    {
        var options = new SplitwiseClientOptions { ApiKey = apiKey };

        var exception = Assert.ThrowsExactly<ArgumentException>(options.Validate);
        Assert.AreEqual(nameof(SplitwiseClientOptions.ApiKey), exception.ParamName);
    }

    [TestMethod]
    public void Validate_WithApiKeyAndTokenProvider_Throws()
    {
        var options = new SplitwiseClientOptions { ApiKey = "key", TokenProvider = new StaticTokenProvider("token") };

        var exception = Assert.ThrowsExactly<ArgumentException>(options.Validate);
        Assert.AreEqual(nameof(SplitwiseClientOptions.TokenProvider), exception.ParamName);
        StringAssert.Contains(exception.Message, "not both");
    }

    [TestMethod]
    [DataRow("api/v3.0/", UriKind.Relative)]
    [DataRow("ftp://secure.splitwise.com/", UriKind.Absolute)]
    public void Validate_WithInvalidBaseAddress_Throws(string address, UriKind kind)
    {
        var options = new SplitwiseClientOptions { ApiKey = "key", BaseAddress = new Uri(address, kind) };

        var exception = Assert.ThrowsExactly<ArgumentException>(options.Validate);
        Assert.AreEqual(nameof(SplitwiseClientOptions.BaseAddress), exception.ParamName);
    }

    [TestMethod]
    public void Validate_WithNullBaseAddress_Throws()
    {
        var options = new SplitwiseClientOptions { ApiKey = "key", BaseAddress = null! };

        var exception = Assert.ThrowsExactly<ArgumentException>(options.Validate);
        Assert.AreEqual(nameof(SplitwiseClientOptions.BaseAddress), exception.ParamName);
    }

    [TestMethod]
    public void Validate_WithHttpBaseAddress_Succeeds()
    {
        new SplitwiseClientOptions { ApiKey = "key", BaseAddress = new Uri("http://localhost:5000/api/") }.Validate();
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public void Validate_WithNonPositiveTimeout_Throws(int seconds)
    {
        var options = new SplitwiseClientOptions { ApiKey = "key", Timeout = TimeSpan.FromSeconds(seconds) };

        var exception = Assert.ThrowsExactly<ArgumentException>(options.Validate);
        Assert.AreEqual(nameof(SplitwiseClientOptions.Timeout), exception.ParamName);
    }

    [TestMethod]
    public void Validate_WithInfiniteTimeout_Succeeds()
    {
        new SplitwiseClientOptions { ApiKey = "key", Timeout = Timeout.InfiniteTimeSpan }.Validate();
    }

    [TestMethod]
    public void Validate_WithNegativeMaxRetries_Throws()
    {
        var options = new SplitwiseClientOptions { ApiKey = "key", MaxRetries = -1 };

        var exception = Assert.ThrowsExactly<ArgumentException>(options.Validate);
        Assert.AreEqual(nameof(SplitwiseClientOptions.MaxRetries), exception.ParamName);
    }

    [TestMethod]
    public void Validate_WithZeroMaxRetries_Succeeds()
    {
        new SplitwiseClientOptions { ApiKey = "key", MaxRetries = 0 }.Validate();
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("  ")]
    public void Validate_WithEmptyUserAgent_Throws(string userAgent)
    {
        var options = new SplitwiseClientOptions { ApiKey = "key", UserAgent = userAgent };

        var exception = Assert.ThrowsExactly<ArgumentException>(options.Validate);
        Assert.AreEqual(nameof(SplitwiseClientOptions.UserAgent), exception.ParamName);
    }
}
