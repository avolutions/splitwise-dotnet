using System.Reflection;

namespace Splitwise.Tests;

[TestClass]
public sealed class AssemblySmokeTests
{
    [TestMethod]
    public void CoreAssembly_Loads()
    {
        var assembly = Assembly.Load("Splitwise");

        Assert.AreEqual("Splitwise", assembly.GetName().Name);
    }
}
