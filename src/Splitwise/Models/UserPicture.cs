namespace Splitwise.Models;

/// <summary>
/// A user's profile picture in the sizes Splitwise provides.
/// </summary>
public sealed record UserPicture
{
    /// <summary>The small picture.</summary>
    public Uri? Small { get; init; }

    /// <summary>The medium picture.</summary>
    public Uri? Medium { get; init; }

    /// <summary>The large picture.</summary>
    public Uri? Large { get; init; }
}
