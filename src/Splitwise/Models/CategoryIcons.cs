namespace Splitwise.Models;

/// <summary>
/// A category's icon in the styles and sizes Splitwise provides.
/// </summary>
public sealed record CategoryIcons
{
    /// <summary>The small slim icon.</summary>
    public Uri? SlimSmall { get; init; }

    /// <summary>The large slim icon.</summary>
    public Uri? SlimLarge { get; init; }

    /// <summary>The large square icon.</summary>
    public Uri? SquareLarge { get; init; }

    /// <summary>The extra large square icon.</summary>
    public Uri? SquareXLarge { get; init; }
}
