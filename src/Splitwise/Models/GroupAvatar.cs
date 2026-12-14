namespace Splitwise.Models;

/// <summary>
/// A group's avatar in the sizes Splitwise provides.
/// </summary>
public sealed record GroupAvatar
{
    /// <summary>The uploaded original, if the group has a custom avatar.</summary>
    public Uri? Original { get; init; }

    /// <summary>The 1000 pixel picture.</summary>
    public Uri? XxLarge { get; init; }

    /// <summary>The 500 pixel picture.</summary>
    public Uri? XLarge { get; init; }

    /// <summary>The 200 pixel picture.</summary>
    public Uri? Large { get; init; }

    /// <summary>The 100 pixel picture.</summary>
    public Uri? Medium { get; init; }

    /// <summary>The 50 pixel picture.</summary>
    public Uri? Small { get; init; }
}
