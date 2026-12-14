namespace Splitwise.Models;

/// <summary>
/// A group's cover photo in the sizes Splitwise provides.
/// </summary>
public sealed record GroupCoverPhoto
{
    /// <summary>The 1000 pixel picture.</summary>
    public Uri? XxLarge { get; init; }

    /// <summary>The 500 pixel picture.</summary>
    public Uri? XLarge { get; init; }
}
