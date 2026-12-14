using System.Text.Json.Nodes;

namespace Splitwise.Tests.Contract;

/// <summary>
/// The bundled OpenAPI spec (<c>openapi/splitwise.bundled.json</c>), read once per test run.
/// </summary>
internal static class BundledSpec
{
    public static string Path { get; } = FindPath();

    private static readonly Lazy<JsonObject> Document = new(() =>
        JsonNode.Parse(File.ReadAllText(Path))!.AsObject());


    public static JsonObject Root => Document.Value;

    public static readonly string[] HttpMethods = ["get", "put", "post", "delete", "options", "head", "patch", "trace"];

    /// <summary>Every operation as (method, path, operation object).</summary>
    public static IEnumerable<(string Method, string Path, JsonObject Operation)> Operations()
    {
        foreach (var (path, item) in Root["paths"]!.AsObject())
        {
            foreach (var (method, operation) in item!.AsObject().Where(p => HttpMethods.Contains(p.Key)))
            {
                yield return (method.ToUpperInvariant(), path, operation!.AsObject());
            }
        }
    }

    /// <summary>Follows a <c>$ref</c> such as <c>#/components/schemas/User</c>, repeatedly.</summary>
    public static JsonObject Resolve(JsonObject node)
    {
        while (node["$ref"] is JsonValue reference)
        {
            var current = (JsonNode)Root;
            foreach (var part in reference.GetValue<string>().TrimStart('#', '/').Split('/'))
            {
                current = current[part.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal)]
                    ?? throw new InvalidOperationException($"Unresolved reference {reference}.");
            }
            node = current.AsObject();
        }
        return node;
    }

    private static string FindPath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(System.IO.Path.Combine(directory.FullName, "Splitwise.slnx")))
            {
                return System.IO.Path.Combine(directory.FullName, "openapi", "splitwise.bundled.json");
            }
        }
        throw new InvalidOperationException("Could not find the repository root (Splitwise.slnx) above " + AppContext.BaseDirectory);
    }
}
