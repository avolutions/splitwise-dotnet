namespace Splitwise.Tests;

[TestClass]
public sealed class StaticTokenProviderTests
{
    [TestMethod]
    public async Task GetAccessTokenAsync_ReturnsTheToken()
    {
        var provider = new StaticTokenProvider("token");

        Assert.AreEqual("token", await provider.GetAccessTokenAsync(CancellationToken.None));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow(" ")]
    public void Constructor_WithoutToken_Throws(string? token)
    {
        Assert.Throws<ArgumentException>(() => new StaticTokenProvider(token!));
    }
}
