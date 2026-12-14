namespace Splitwise.IntegrationTests;

/// <summary>
/// The shared client for the live API tests. Every test is skipped (inconclusive) unless <c>SPLITWISE_API_KEY</c> is set.
/// </summary>
internal static class LiveApi
{
    public const string ApiKeyVariable = "SPLITWISE_API_KEY";

    private static readonly Lazy<SplitwiseClient?> SharedClient = new(() =>
    {
        var apiKey = Environment.GetEnvironmentVariable(ApiKeyVariable);
        return string.IsNullOrWhiteSpace(apiKey)
            ? null
            : new SplitwiseClient(new SplitwiseClientOptions { ApiKey = apiKey, UserAgent = "Splitwise.IntegrationTests" });
    });

    /// <summary>The client, or an inconclusive result if no API key is set.</summary>
    public static SplitwiseClient Client =>
        SharedClient.Value ?? throw new AssertInconclusiveException($"Set {ApiKeyVariable} to run the live API tests.");
}
