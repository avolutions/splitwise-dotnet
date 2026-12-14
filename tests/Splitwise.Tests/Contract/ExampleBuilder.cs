using System.Text.Json.Nodes;

namespace Splitwise.Tests.Contract;

/// <summary>
/// Builds a JSON value that follows a schema of the spec: every documented property is present, filled with the
/// schema's <c>example</c> where it has one and with a plausible value of the right type and format otherwise.
/// </summary>
/// <remarks>
/// With <c>successful</c>, <c>errors</c> is always empty and <c>success</c> always true, so the built response
/// describes a successful call. Without it, error schemas get their documented example messages.
/// </remarks>
internal static class ExampleBuilder
{
    public static JsonNode? Build(JsonObject schema, bool successful) => Build(schema, propertyName: null, depth: 0, successful);

    private static JsonNode? Build(JsonObject schema, string? propertyName, int depth, bool successful)
    {
        schema = BundledSpec.Resolve(schema);
        if (depth > 12)
        {
            throw new InvalidOperationException("The schema nests too deeply; is it recursive?");
        }

        switch (successful ? propertyName : null)
        {
            case "errors":
                return schema["type"]?.GetValue<string>() == "array" ? new JsonArray() : new JsonObject();
            case "success":
                return JsonValue.Create(true);
        }

        if (schema["example"] is { } example)
        {
            return example.DeepClone();
        }
        if (schema["allOf"] is JsonArray allOf)
        {
            var merged = new JsonObject();
            foreach (var part in allOf.Select(p => Build(p!.AsObject(), propertyName, depth + 1, successful)))
            {
                if (part is JsonObject partObject)
                {
                    foreach (var (name, value) in partObject)
                    {
                        merged[name] = value?.DeepClone();
                    }
                }
            }
            return merged;
        }
        if (schema["oneOf"] is JsonArray oneOf)
        {
            return Build(oneOf[0]!.AsObject(), propertyName, depth + 1, successful);
        }
        if (schema["enum"] is JsonArray values)
        {
            return values.FirstOrDefault(v => v is not null)?.DeepClone();
        }

        var type = schema["type"]?.GetValue<string>() ?? (schema["properties"] is not null ? "object" : null);
        var format = schema["format"]?.GetValue<string>();
        return type switch
        {
            "object" => BuildObject(schema, depth, successful),
            "array" => new JsonArray(Build(schema["items"]!.AsObject(), propertyName: null, depth + 1, successful)),
            "integer" => JsonValue.Create(1L),
            "number" => JsonValue.Create(1.5m),
            "boolean" => JsonValue.Create(true),
            "string" => format switch
            {
                "date-time" => JsonValue.Create("2020-01-02T03:04:05Z"),
                "uri" => JsonValue.Create("https://example.com/image.png"),
                _ => JsonValue.Create("example"),
            },
            _ => new JsonObject(),
        };
    }

    private static JsonObject BuildObject(JsonObject schema, int depth, bool successful)
    {
        var result = new JsonObject();
        if (schema["properties"] is JsonObject properties)
        {
            foreach (var (name, property) in properties)
            {
                result[name] = Build(property!.AsObject(), name, depth + 1, successful);
            }
        }
        return result;
    }
}
