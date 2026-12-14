// Updates the Splitwise OpenAPI spec in openapi/ from https://github.com/splitwise/api-docs.
//
// Usage (from anywhere in the repository):
//   dotnet run eng/update-spec.cs [-- [--ref <branch|tag|commit>] [--summary <file>]]
//
//   --ref      upstream ref to import (default: main)
//   --summary  also write the summary as Markdown to this file (used as the pull request body by update-spec.yml)
//
// Exits with 1 if the build or the tests fail after the update; the files are updated and the summary is written
// anyway, so the failure can be reviewed.
//
// Requires Node.js (for npx) to bundle the spec with Redocly. Node is only needed here, never to build the library.
// Set GITHUB_TOKEN to avoid the GitHub API rate limit for anonymous requests.

using System.ComponentModel;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

const string UpstreamRepository = "splitwise/api-docs";
const string RedoclyCli = "@redocly/cli@2.91.0";

// The entry file and the folders its relative $refs point into.
string[] specEntries = ["splitwise.yaml", "paths", "schemas", "responses"];

var gitRef = "main";
string? summaryFile = null;
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--ref" && i + 1 < args.Length)
    {
        gitRef = args[++i];
    }
    else if (args[i] == "--summary" && i + 1 < args.Length)
    {
        summaryFile = Path.GetFullPath(args[++i]);
    }
    else
    {
        Console.Error.WriteLine("Usage: dotnet run eng/update-spec.cs [-- [--ref <branch|tag|commit>] [--summary <file>]]");
        return 1;
    }
}

var repoRoot = FindRepositoryRoot();
var openApiDirectory = Path.Combine(repoRoot, "openapi");
var upstreamDirectory = Path.Combine(openApiDirectory, "upstream");
var bundlePath = Path.Combine(openApiDirectory, "splitwise.bundled.json");
var specVersionPath = Path.Combine(openApiDirectory, "SPEC_VERSION");
var generatedPath = Path.Combine(repoRoot, "src", "Splitwise", "Generated", "SplitwiseDtos.g.cs");

// Remember the current state for the summary at the end.
var oldSpec = File.Exists(bundlePath) ? JsonNode.Parse(await File.ReadAllTextAsync(bundlePath)) : null;
var oldOperations = ReadOperations(oldSpec);
var oldSchemas = ReadSchemas(oldSpec);
var oldTypes = File.Exists(generatedPath) ? ReadGeneratedTypes(await File.ReadAllTextAsync(generatedPath)) : [];
var oldCommit = File.Exists(specVersionPath)
    ? (await File.ReadAllLinesAsync(specVersionPath)).FirstOrDefault(line => line.StartsWith("commit: ", StringComparison.Ordinal))?["commit: ".Length..]
    : null;

using var http = new HttpClient();
http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("splitwise-dotnet-update-spec", "1.0"));
http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
if (!string.IsNullOrEmpty(token))
{
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
}

// 1. Resolve the ref to an exact commit, so SPEC_VERSION always names what was imported.
Console.WriteLine($"Resolving {UpstreamRepository}@{gitRef} ...");
var commitJson = await http.GetStringAsync(new Uri($"https://api.github.com/repos/{UpstreamRepository}/commits/{gitRef}"));
string sha;
DateTimeOffset commitDate;
using (var commit = JsonDocument.Parse(commitJson))
{
    sha = commit.RootElement.GetProperty("sha").GetString()
        ?? throw new InvalidOperationException("GitHub returned a commit without a SHA.");
    commitDate = commit.RootElement.GetProperty("commit").GetProperty("committer").GetProperty("date").GetDateTimeOffset();
}
Console.WriteLine($"  commit {sha} ({commitDate:yyyy-MM-dd})");

// 2. Download the tarball of that commit and copy the spec files into openapi/upstream/.
var tempDirectory = Directory.CreateTempSubdirectory("splitwise-spec-");
try
{
    Console.WriteLine("Downloading ...");
    await using (var tarball = await http.GetStreamAsync(new Uri($"https://api.github.com/repos/{UpstreamRepository}/tarball/{sha}")))
    await using (var tar = new GZipStream(tarball, CompressionMode.Decompress))
    {
        await TarFile.ExtractToDirectoryAsync(tar, tempDirectory.FullName, overwriteFiles: false);
    }

    // GitHub tarballs contain a single top-level folder named <owner>-<repo>-<short sha>.
    var sourceRoot = Directory.GetDirectories(tempDirectory.FullName).Single();

    if (Directory.Exists(upstreamDirectory))
    {
        Directory.Delete(upstreamDirectory, recursive: true);
    }
    Directory.CreateDirectory(upstreamDirectory);

    var fileCount = 0;
    foreach (var entry in specEntries)
    {
        var source = Path.Combine(sourceRoot, entry);
        var target = Path.Combine(upstreamDirectory, entry);
        if (File.Exists(source))
        {
            File.Copy(source, target);
            fileCount++;
        }
        else if (Directory.Exists(source))
        {
            fileCount += CopyDirectory(source, target);
        }
        else
        {
            throw new InvalidOperationException($"Upstream no longer contains '{entry}'. Update specEntries in eng/update-spec.cs.");
        }
    }
    Console.WriteLine($"  copied {fileCount} files to openapi/upstream/");
}
finally
{
    tempDirectory.Delete(recursive: true);
}

// 3. Bundle the multi-file spec into one JSON document. Redocly resolves the relative $refs (including the
//    non-standard `paths: $ref`) and turns schemas referenced by file into named entries under components.
Console.WriteLine($"Bundling with {RedoclyCli} ...");
Environment.SetEnvironmentVariable("REDOCLY_TELEMETRY", "off");
Environment.SetEnvironmentVariable("REDOCLY_SUPPRESS_UPDATE_NOTICE", "true");
Environment.SetEnvironmentVariable("NPM_CONFIG_UPDATE_NOTIFIER", "false");
var redoclyOutput = Path.Combine(Path.GetTempPath(), $"splitwise-bundle-{Guid.NewGuid():N}.json");
JsonNode spec;
try
{
    await RunAsync(
        FindOnPath(OperatingSystem.IsWindows() ? "npx.cmd" : "npx"),
        ["--yes", RedoclyCli, "bundle", "openapi/upstream/splitwise.yaml", "--output", redoclyOutput, "--ext", "json"],
        repoRoot);
    spec = JsonNode.Parse(await File.ReadAllTextAsync(redoclyOutput))
        ?? throw new InvalidOperationException("Redocly produced an empty bundle.");
}
finally
{
    File.Delete(redoclyOutput);
}

// Give every schema and response exactly one PascalCase name, so the generated C# types get clean names.
NormalizeComponentNames(spec, "schemas", new Dictionary<string, string>
{
    // From schemas/expense/common.yaml: the properties shared by expenses and expense requests.
    ["common"] = "ExpenseCommon",
});
NormalizeComponentNames(spec, "responses", new Dictionary<string, string>());
var namedBodies = NameInlineBodies(spec);
Console.WriteLine($"  named {namedBodies} inline request and response bodies");

// 4. Fix known errors in the upstream spec with openapi/patches.json (RFC 6902 JSON Patch, reasons in patches.md).
//    Paths in the patches use the normalized names from step 3.
var patches = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(openApiDirectory, "patches.json"))) as JsonArray
    ?? throw new InvalidOperationException("openapi/patches.json must contain a JSON array.");
ApplyJsonPatch(spec, patches);
Console.WriteLine($"  applied {patches.Count} operations from openapi/patches.json");

var bundledJson = spec.ToJsonString(new JsonSerializerOptions
{
    WriteIndented = true,
    NewLine = "\n",
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep quotes, <, > and non-ASCII text readable
}) + "\n";
await File.WriteAllTextAsync(bundlePath, bundledJson);
Console.WriteLine("  wrote openapi/splitwise.bundled.json");

// 5. Generate the internal DTOs with NSwag (local dotnet tool, config in openapi/nswag.json).
//    NSwag reads a copy of the bundle without enum value lists, so enum-like properties become plain strings:
//    generated C# enums would throw on any value Splitwise adds later. The public models map these strings to
//    their own enums, which have an Unknown member.
Console.WriteLine("Generating DTOs with NSwag ...");
var codegenInput = Path.Combine(Path.GetTempPath(), $"splitwise-codegen-{Guid.NewGuid():N}.json");
try
{
    var codegenSpec = spec.DeepClone();
    RemoveEnums(codegenSpec);
    await File.WriteAllTextAsync(codegenInput, codegenSpec.ToJsonString());
    await RunAsync("dotnet", ["tool", "restore"], repoRoot);
    await RunAsync("dotnet", ["nswag", "run", "openapi/nswag.json", $"/variables:Input={codegenInput}"], repoRoot);
}
finally
{
    File.Delete(codegenInput);
}
Console.WriteLine("  wrote src/Splitwise/Generated/SplitwiseDtos.g.cs");

// 6. Record the imported version.
var specVersion = $"""
    repository: https://github.com/{UpstreamRepository}
    commit: {sha}
    date: {commitDate.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}

    """.ReplaceLineEndings("\n");
await File.WriteAllTextAsync(specVersionPath, specVersion);
Console.WriteLine("  wrote openapi/SPEC_VERSION");

// 7. Build and test with the new spec. A failure is reported in the summary instead of stopping here.
Console.WriteLine("Building and testing ...");
var buildPassed = await TryRunAsync("dotnet", ["build", "-warnaserror"], repoRoot);
var testsPassed = buildPassed && await TryRunAsync("dotnet", ["test", "--no-build"], repoRoot);

// 8. Summary: endpoint changes (method + path), generated type changes, build and test results.
//    The public API cannot change here: generated types are internal, and any change to the public surface fails
//    the build through the public API analyzer (PublicAPI.Shipped.txt / PublicAPI.Unshipped.txt).
var newOperations = ReadOperations(spec);
var newTypes = ReadGeneratedTypes(await File.ReadAllTextAsync(generatedPath));
var summary = new List<string>
{
    "## Splitwise API spec update",
    "",
    oldCommit is null || oldCommit == sha
        ? $"Upstream: [{UpstreamRepository}@{sha[..7]}](https://github.com/{UpstreamRepository}/commit/{sha}) ({commitDate:yyyy-MM-dd})"
        : $"Upstream: [{UpstreamRepository}@{sha[..7]}](https://github.com/{UpstreamRepository}/commit/{sha}) ({commitDate:yyyy-MM-dd}), "
          + $"previously [{oldCommit[..7]}](https://github.com/{UpstreamRepository}/compare/{oldCommit}...{sha})",
    "",
    "### Endpoints",
    "",
};
summary.AddRange(ListChanges(
    added: newOperations.Keys.Except(oldOperations.Keys),
    removed: oldOperations.Keys.Except(newOperations.Keys),
    changed: newOperations.Keys.Intersect(oldOperations.Keys).Where(key => !JsonNode.DeepEquals(newOperations[key], oldOperations[key])),
    none: "No endpoint changes."));
var newSchemas = ReadSchemas(spec);
summary.AddRange(["", "### Schemas", ""]);
summary.AddRange(ListChanges(
    added: newSchemas.Keys.Except(oldSchemas.Keys),
    removed: oldSchemas.Keys.Except(newSchemas.Keys),
    changed: newSchemas.Keys.Intersect(oldSchemas.Keys).Where(key => !JsonNode.DeepEquals(newSchemas[key], oldSchemas[key])),
    none: "No schema changes."));
summary.AddRange(["", "### Generated types (internal)", ""]);
summary.AddRange(ListChanges(
    added: newTypes.Except(oldTypes),
    removed: oldTypes.Except(newTypes),
    changed: [],
    none: "No types added or removed."));
summary.AddRange(
[
    "",
    "### Build and tests",
    "",
    $"- `dotnet build -warnaserror`: {(buildPassed ? "passed" : "**failed**")}",
    $"- `dotnet test`: {(testsPassed ? "passed" : buildPassed ? "**failed**" : "not run")}",
]);

Console.WriteLine();
foreach (var line in summary)
{
    Console.WriteLine(line);
}
if (summaryFile is not null)
{
    await File.WriteAllLinesAsync(summaryFile, summary);
}

return buildPassed && testsPassed ? 0 : 1;

// Schema name -> schema, from components/schemas.
static Dictionary<string, JsonNode?> ReadSchemas(JsonNode? spec) =>
    (spec?["components"]?["schemas"]?.AsObject() ?? []).ToDictionary(entry => entry.Key, entry => entry.Value);

// "METHOD /path" -> operation, for every operation in the spec. An operation counts as changed when its own
// definition changes; changes to the schemas it references are listed under Schemas.
static Dictionary<string, JsonNode?> ReadOperations(JsonNode? spec)
{
    var operations = new Dictionary<string, JsonNode?>();
    foreach (var (path, pathItem) in spec?["paths"]?.AsObject() ?? [])
    {
        foreach (var (method, operation) in pathItem?.AsObject() ?? [])
        {
            if (method is "get" or "post" or "put" or "patch" or "delete")
            {
                operations[$"{method.ToUpperInvariant()} {path}"] = operation;
            }
        }
    }
    return operations;
}

static HashSet<string> ReadGeneratedTypes(string code) =>
    [.. System.Text.RegularExpressions.Regex.Matches(code, @"internal (?:partial class|enum) (\w+)").Select(match => match.Groups[1].Value)];

static IEnumerable<string> ListChanges(IEnumerable<string> added, IEnumerable<string> removed, IEnumerable<string> changed, string none)
{
    var lines = added.Order().Select(item => $"- Added: `{item}`")
        .Concat(removed.Order().Select(item => $"- Removed: `{item}`"))
        .Concat(changed.Order().Select(item => $"- Changed: `{item}`"))
        .ToList();
    return lines.Count > 0 ? lines : [none];
}

static async Task<bool> TryRunAsync(string fileName, string[] arguments, string workingDirectory)
{
    try
    {
        await RunAsync(fileName, arguments, workingDirectory);
        return true;
    }
    catch (InvalidOperationException exception)
    {
        Console.Error.WriteLine(exception.Message);
        return false;
    }
}

// Redocly names the schemas it pulls in from files after the file (user, by_shares), and keeps upstream's own
// named entries (User) as pointers to them, so every model would exist twice. This merges each pointer with its
// target under the pointer's name, renames everything else to PascalCase (or to the given override), and
// updates every $ref in the document.
static void NormalizeComponentNames(JsonNode spec, string kind, IReadOnlyDictionary<string, string> overrides)
{
    if (spec["components"]?[kind] is not JsonObject components)
    {
        return;
    }
    var prefix = $"#/components/{kind}/";

    // Pointers: entries that are only { "$ref": "#/components/<kind>/<target>" }. Maps target -> pointer name.
    var pointerByTarget = new Dictionary<string, string>();
    foreach (var (name, value) in components)
    {
        if (value is JsonObject { Count: 1 } entry
            && entry["$ref"]?.GetValue<string>() is { } reference
            && reference.StartsWith(prefix, StringComparison.Ordinal))
        {
            var target = reference[prefix.Length..];
            if (!components.ContainsKey(target) || !pointerByTarget.TryAdd(target, name))
            {
                throw new InvalidOperationException($"components/{kind}/{name}: unexpected pointer to '{target}'.");
            }
        }
    }

    var renames = new Dictionary<string, string>();
    var entries = components.ToList();
    components.Clear();
    foreach (var (name, value) in entries)
    {
        if (pointerByTarget.ContainsValue(name))
        {
            continue; // merged into its target below
        }

        var hasPointer = pointerByTarget.TryGetValue(name, out var pointerName);
        var newName = overrides.TryGetValue(name, out var overrideName)
            ? overrideName
            : ToPascalCase(hasPointer ? pointerName! : name);
        if (components.ContainsKey(newName))
        {
            throw new InvalidOperationException($"components/{kind}: two entries would be named '{newName}'.");
        }

        components[newName] = value;
        renames[name] = newName;
        if (hasPointer)
        {
            renames[pointerName!] = newName;
        }
    }

    RewriteReferences(spec, prefix, renames);
}

static void RewriteReferences(JsonNode? node, string prefix, Dictionary<string, string> renames)
{
    switch (node)
    {
        case JsonObject obj:
            if (obj["$ref"] is JsonValue value
                && value.GetValue<string>() is { } reference
                && reference.StartsWith(prefix, StringComparison.Ordinal)
                && renames.TryGetValue(reference[prefix.Length..], out var newName))
            {
                obj["$ref"] = prefix + newName;
            }
            foreach (var (_, child) in obj)
            {
                RewriteReferences(child, prefix, renames);
            }
            break;
        case JsonArray array:
            foreach (var child in array)
            {
                RewriteReferences(child, prefix, renames);
            }
            break;
    }
}

// Upstream writes most request and response bodies inline, which generators name Body, Body2, Response17 ...
// This moves each inline JSON body into components/schemas under a name taken from its endpoint
// (/create_group -> CreateGroupRequest, CreateGroupResponse, CreateGroup400Response) and points to it with a $ref.
static int NameInlineBodies(JsonNode spec)
{
    var schemas = spec["components"]?["schemas"] as JsonObject
        ?? throw new InvalidOperationException("The spec has no components/schemas.");
    var count = 0;

    void Extract(JsonNode? content, string name)
    {
        if (content?["application/json"] is not JsonObject json || json["schema"] is not JsonObject schema || schema.ContainsKey("$ref"))
        {
            return;
        }
        if (!schemas.TryAdd(name, schema.DeepClone()))
        {
            throw new InvalidOperationException($"components/schemas/{name} already exists.");
        }
        json["schema"] = new JsonObject { ["$ref"] = $"#/components/schemas/{name}" };
        count++;
    }

    foreach (var (path, pathItem) in spec["paths"]!.AsObject())
    {
        var operationName = ToPascalCase(path.TrimStart('/').Split('/')[0]);
        foreach (var (method, operation) in pathItem!.AsObject())
        {
            if (method is not ("get" or "post" or "put" or "patch" or "delete") || operation is not JsonObject)
            {
                continue;
            }
            Extract(operation["requestBody"]?["content"], $"{operationName}Request");
            foreach (var (status, response) in operation["responses"]?.AsObject() ?? [])
            {
                Extract(response?["content"], status == "200" ? $"{operationName}Response" : $"{operationName}{status}Response");
            }
        }
    }
    return count;
}

static void RemoveEnums(JsonNode? node)
{
    switch (node)
    {
        case JsonObject obj:
            if (obj["enum"] is JsonArray && obj["type"] is JsonValue)
            {
                obj.Remove("enum");
            }
            foreach (var (_, child) in obj)
            {
                RemoveEnums(child);
            }
            break;
        case JsonArray array:
            foreach (var child in array)
            {
                RemoveEnums(child);
            }
            break;
    }
}

// Minimal RFC 6902 JSON Patch: add, remove, replace and test. Any operation that does not apply fails the update,
// so a patch that no longer matches upstream is noticed instead of silently skipped.
static void ApplyJsonPatch(JsonNode document, JsonArray operations)
{
    for (var i = 0; i < operations.Count; i++)
    {
        var operation = operations[i] as JsonObject;
        var op = operation?["op"]?.GetValue<string>();
        var path = operation?["path"]?.GetValue<string>();
        try
        {
            if (operation is null || op is null || path is null || !path.StartsWith('/'))
            {
                throw new InvalidOperationException("needs \"op\" and a \"path\" starting with '/'");
            }

            // Walk to the parent of the target. JSON Pointer escapes '/' as ~1 and '~' as ~0.
            var tokens = path[1..].Split('/').Select(token => token.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal)).ToArray();
            var parent = document;
            foreach (var token in tokens[..^1])
            {
                parent = GetChild(parent, token);
            }
            var key = tokens[^1];
            var value = operation["value"]?.DeepClone();

            switch (op)
            {
                case "test":
                    if (!JsonNode.DeepEquals(GetChild(parent, key), value))
                    {
                        throw new InvalidOperationException($"expected {value?.ToJsonString() ?? "null"} but found {GetChild(parent, key)?.ToJsonString() ?? "null"}");
                    }
                    break;
                case "add" when parent is JsonObject obj:
                    obj[key] = value;
                    break;
                case "add" when parent is JsonArray array:
                    if (key == "-")
                    {
                        array.Add(value);
                    }
                    else
                    {
                        array.Insert(ParseIndex(array, key, allowEnd: true), value);
                    }
                    break;
                case "replace":
                    _ = GetChild(parent, key); // must exist
                    if (parent is JsonObject replaceObj)
                    {
                        replaceObj[key] = value;
                    }
                    else
                    {
                        parent.AsArray()[ParseIndex(parent.AsArray(), key, allowEnd: false)] = value;
                    }
                    break;
                case "remove":
                    _ = GetChild(parent, key); // must exist
                    if (parent is JsonObject removeObj)
                    {
                        removeObj.Remove(key);
                    }
                    else
                    {
                        parent.AsArray().RemoveAt(ParseIndex(parent.AsArray(), key, allowEnd: false));
                    }
                    break;
                default:
                    throw new InvalidOperationException($"unsupported operation '{op}' (supported: add, remove, replace, test)");
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or KeyNotFoundException)
        {
            throw new InvalidOperationException($"openapi/patches.json, operation {i} ({op} {path}): {exception.Message}", exception);
        }
    }

    static JsonNode GetChild(JsonNode node, string token) => node switch
    {
        JsonObject obj when obj.TryGetPropertyValue(token, out var child) && child is not null => child,
        JsonArray array => array[ParseIndex(array, token, allowEnd: false)]
            ?? throw new KeyNotFoundException($"'{token}' is null"),
        _ => throw new KeyNotFoundException($"'{token}' not found"),
    };

    static int ParseIndex(JsonArray array, string token, bool allowEnd)
    {
        var max = allowEnd ? array.Count : array.Count - 1;
        return int.TryParse(token, out var index) && index >= 0 && index <= max
            ? index
            : throw new KeyNotFoundException($"array index '{token}' out of range");
    }
}

static string ToPascalCase(string name) =>
    string.Concat(name.Split(['_', '-'], StringSplitOptions.RemoveEmptyEntries).Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

// Returns the full path of a program on the PATH. Windows batch files such as npx.cmd misbehave when
// started by bare name from another process (they resolve their own folder to the working directory).
static string FindOnPath(string fileName)
{
    var directories = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
    return directories.Select(directory => Path.Combine(directory, fileName)).FirstOrDefault(File.Exists)
        ?? throw new InvalidOperationException($"'{fileName}' was not found on the PATH. Is it installed?");
}

static async Task RunAsync(string fileName, string[] arguments, string workingDirectory)
{
    var startInfo = new ProcessStartInfo(fileName) { WorkingDirectory = workingDirectory };
    foreach (var argument in arguments)
    {
        startInfo.ArgumentList.Add(argument);
    }

    Process process;
    try
    {
        process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Could not start '{fileName}'.");
    }
    catch (Win32Exception exception)
    {
        throw new InvalidOperationException($"'{fileName}' was not found. Is it installed and on the PATH?", exception);
    }

    using (process)
    {
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"'{fileName} {string.Join(' ', arguments)}' failed with exit code {process.ExitCode}.");
        }
    }
}

static int CopyDirectory(string source, string target)
{
    Directory.CreateDirectory(target);
    var count = 0;
    foreach (var file in Directory.GetFiles(source))
    {
        File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        count++;
    }
    foreach (var directory in Directory.GetDirectories(source))
    {
        count += CopyDirectory(directory, Path.Combine(target, Path.GetFileName(directory)));
    }
    return count;
}

static string FindRepositoryRoot()
{
    var start = AppContext.GetData("EntryPointFileDirectoryPath") as string ?? Directory.GetCurrentDirectory();
    for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Splitwise.slnx")))
        {
            return directory.FullName;
        }
    }
    throw new InvalidOperationException("Repository root (the folder with Splitwise.slnx) not found.");
}
