using System.Reflection;
using System.Text.Json;
using Splitwise.Internal;

namespace Splitwise.Tests;

/// <summary>
/// Keeps the endpoint registry, the client structure and the bundled OpenAPI spec in line. When the weekly spec
/// update adds, removes or moves an endpoint, these tests fail and list exactly what differs.
/// </summary>
[TestClass]
public sealed class EndpointCoverageTests
{
    // Registry groups whose resource client is not written yet. Remove a group here when its client is added.
    private static readonly HashSet<string> PendingClients = ["Groups", "Friends", "Expenses", "Comments", "Notifications", "Other"];

    private static readonly string[] HttpMethods = ["get", "put", "post", "delete", "options", "head", "patch", "trace"];

    [TestMethod]
    public void Registry_MatchesTheSpec_EndpointByEndpoint()
    {
        var spec = SpecEndpoints();
        var registry = RegistryEndpoints();

        var missing = spec.Keys.Except(registry.Keys).Order(StringComparer.Ordinal).ToList();
        var unknown = registry.Keys.Except(spec.Keys).Order(StringComparer.Ordinal).ToList();
        var misplaced = spec.Keys.Intersect(registry.Keys)
            .Where(endpoint => !string.Equals(spec[endpoint], registry[endpoint], StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal)
            .Select(endpoint => $"{endpoint}: tagged '{spec[endpoint]}' in the spec, but in Endpoints.{registry[endpoint]}")
            .ToList();

        var problems = new List<string>();
        problems.AddRange(missing.Select(endpoint => $"Missing from Endpoints: {endpoint} (tag '{spec[endpoint]}')"));
        problems.AddRange(unknown.Select(endpoint => $"Not in the spec: {endpoint} (Endpoints.{registry[endpoint]})"));
        problems.AddRange(misplaced);

        Assert.IsEmpty(problems, "The endpoint registry differs from openapi/splitwise.bundled.json:\n" + string.Join("\n", problems));
    }

    [TestMethod]
    public void Registry_HasAllTwentySevenEndpoints()
    {
        // A sanity check that the spec was found and read; update the number when Splitwise changes its API.
        Assert.HasCount(27, SpecEndpoints());
    }

    [TestMethod]
    public void EveryRegistryGroup_HasAClientProperty()
    {
        var properties = typeof(ISplitwiseClient).GetProperties().Select(p => p.Name).ToHashSet();
        var groups = typeof(Endpoints).GetNestedTypes(BindingFlags.NonPublic).Select(t => t.Name).ToList();

        var missing = groups.Where(g => !properties.Contains(g) && !PendingClients.Contains(g)).ToList();
        var stalePending = PendingClients.Where(properties.Contains).ToList();

        Assert.IsEmpty(missing, "ISplitwiseClient has no property for: " + string.Join(", ", missing));
        Assert.IsEmpty(stalePending, "Remove from PendingClients, the client exists: " + string.Join(", ", stalePending));
    }

    [TestMethod]
    public void EveryClientProperty_HasARegistryGroup()
    {
        var groups = typeof(Endpoints).GetNestedTypes(BindingFlags.NonPublic).Select(t => t.Name).ToHashSet();
        var extra = typeof(ISplitwiseClient).GetProperties().Select(p => p.Name).Where(p => !groups.Contains(p)).ToList();

        Assert.IsEmpty(extra, "ISplitwiseClient properties without an Endpoints group: " + string.Join(", ", extra));
    }

    // "GET /get_user/{id}" -> tag, read from the bundled spec.
    private static Dictionary<string, string> SpecEndpoints()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(SpecPath()));
        var endpoints = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in document.RootElement.GetProperty("paths").EnumerateObject())
        {
            foreach (var operation in path.Value.EnumerateObject().Where(o => HttpMethods.Contains(o.Name)))
            {
                var tag = operation.Value.TryGetProperty("tags", out var tags) && tags.GetArrayLength() > 0
                    ? tags[0].GetString() ?? "(none)"
                    : "(none)";
                endpoints.Add($"{operation.Name.ToUpperInvariant()} {path.Name}", tag);
            }
        }
        return endpoints;
    }

    // "GET /get_user/{id}" -> registry group, read from Endpoints by reflection.
    private static Dictionary<string, string> RegistryEndpoints()
    {
        var endpoints = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var group in typeof(Endpoints).GetNestedTypes(BindingFlags.NonPublic))
        {
            foreach (var field in group.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(Endpoint)))
            {
                var endpoint = (Endpoint)field.GetValue(null)!;
                Assert.IsTrue(endpoints.TryAdd(endpoint.ToString(), group.Name), $"{endpoint} is registered twice.");
            }
        }
        return endpoints;
    }

    private static string SpecPath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Splitwise.slnx")))
            {
                return Path.Combine(directory.FullName, "openapi", "splitwise.bundled.json");
            }
        }
        throw new InvalidOperationException("Could not find the repository root (Splitwise.slnx) above " + AppContext.BaseDirectory);
    }
}
