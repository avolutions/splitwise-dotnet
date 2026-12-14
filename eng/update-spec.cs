// Updates the Splitwise OpenAPI spec in openapi/ from https://github.com/splitwise/api-docs.
//
// Usage (from anywhere in the repository):
//   dotnet run eng/update-spec.cs [-- --ref <branch|tag|commit>]     (default ref: main)
//
// Requires Node.js (for npx) to bundle the spec with Redocly. Node is only needed here, never to build the library.
// Set GITHUB_TOKEN to avoid the GitHub API rate limit for anonymous requests.

using System.ComponentModel;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.Json;

const string UpstreamRepository = "splitwise/api-docs";
const string RedoclyCli = "@redocly/cli@2.91.0";

// The entry file and the folders its relative $refs point into.
string[] specEntries = ["splitwise.yaml", "paths", "schemas", "responses"];

var gitRef = "main";
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--ref" && i + 1 < args.Length)
    {
        gitRef = args[++i];
    }
    else
    {
        Console.Error.WriteLine("Usage: dotnet run eng/update-spec.cs [-- --ref <branch|tag|commit>]");
        return 1;
    }
}

var repoRoot = FindRepositoryRoot();
var openApiDirectory = Path.Combine(repoRoot, "openapi");
var upstreamDirectory = Path.Combine(openApiDirectory, "upstream");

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
await RunAsync(
    FindOnPath(OperatingSystem.IsWindows() ? "npx.cmd" : "npx"),
    ["--yes", RedoclyCli, "bundle", "openapi/upstream/splitwise.yaml", "--output", "openapi/splitwise.bundled.json", "--ext", "json"],
    repoRoot);
Console.WriteLine("  wrote openapi/splitwise.bundled.json");

// 6. Record the imported version.
var specVersion = $"""
    repository: https://github.com/{UpstreamRepository}
    commit: {sha}
    date: {commitDate.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}

    """.ReplaceLineEndings("\n");
await File.WriteAllTextAsync(Path.Combine(openApiDirectory, "SPEC_VERSION"), specVersion);
Console.WriteLine("  wrote openapi/SPEC_VERSION");

return 0;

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
