namespace Splitwise.IntegrationTests;

[TestClass]
public sealed class LiveApiTests
{
    [TestMethod]
    public void RequiresApiKey()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SPLITWISE_API_KEY")))
        {
            Assert.Inconclusive("Set SPLITWISE_API_KEY to run the live API tests.");
        }
    }
}
