using System.Text.Json;

namespace Splitwise.Internal;

/// <summary>
/// Reads the error information from a Splitwise response body. Splitwise uses several shapes:
/// <list type="bullet">
/// <item><c>{"error": "message"}</c> (401)</item>
/// <item><c>{"errors": {"base": ["message"]}}</c> (403, 404, 400 and failed writes)</item>
/// <item><c>{"errors": {"cost": ["message"]}}</c>: messages per request field</item>
/// <item><c>{"errors": ["message"]}</c> (undelete_group)</item>
/// <item><c>{"success": false}</c>, with or without messages</item>
/// </list>
/// </summary>
internal sealed class ErrorParser
{
    private readonly List<string> _errors = [];
    private readonly Dictionary<string, string[]> _fieldErrors = new(StringComparer.Ordinal);

    private ErrorParser()
    {
    }

    /// <summary>All messages, flattened. Field messages are prefixed with the field name: <c>"cost: must be positive"</c>.</summary>
    public IReadOnlyList<string> Errors => _errors;

    /// <summary>Messages per request field. <c>base</c> messages are general and are not listed here.</summary>
    public IReadOnlyDictionary<string, string[]> FieldErrors => _fieldErrors;

    /// <summary>True if the body contains <c>"success": false</c>.</summary>
    public bool ReportedFailure { get; private set; }

    /// <summary>True if the body reports a failure: any error message, or <c>"success": false</c>.</summary>
    public bool HasErrors => _errors.Count > 0 || ReportedFailure;

    /// <summary>Parses an already parsed JSON body.</summary>
    public static ErrorParser Parse(JsonElement root)
    {
        var parser = new ErrorParser();
        if (root.ValueKind != JsonValueKind.Object)
        {
            return parser;
        }

        if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String)
        {
            parser.AddGeneral(error.GetString());
        }

        if (root.TryGetProperty("errors", out var errors))
        {
            switch (errors.ValueKind)
            {
                case JsonValueKind.String:
                    parser.AddGeneral(errors.GetString());
                    break;
                case JsonValueKind.Array:
                    foreach (var message in Messages(errors))
                    {
                        parser.AddGeneral(message);
                    }
                    break;
                case JsonValueKind.Object:
                    foreach (var field in errors.EnumerateObject())
                    {
                        parser.AddField(field.Name, Messages(field.Value));
                    }
                    break;
            }
        }

        parser.ReportedFailure = root.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.False;
        return parser;
    }

    /// <summary>Parses a body that may not be JSON at all, for example an HTML error page.</summary>
    public static ErrorParser Parse(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return new ErrorParser();
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            return Parse(document.RootElement);
        }
        catch (JsonException)
        {
            return new ErrorParser();
        }
    }

    private void AddGeneral(string? message)
    {
        if (!string.IsNullOrWhiteSpace(message))
        {
            _errors.Add(message);
        }
    }

    private void AddField(string field, string[] messages)
    {
        if (messages.Length == 0)
        {
            return;
        }

        if (field == "base")
        {
            _errors.AddRange(messages);
            return;
        }

        _fieldErrors[field] = messages;
        _errors.AddRange(messages.Select(message => $"{field}: {message}"));
    }

    // A message list is usually an array of strings, sometimes a single string.
    private static string[] Messages(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() is { Length: > 0 } single ? [single] : [],
        JsonValueKind.Array => [.. value.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString()!)
            .Where(message => !string.IsNullOrWhiteSpace(message))],
        _ => [],
    };
}
