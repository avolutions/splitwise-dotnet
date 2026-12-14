namespace Splitwise.Models;

/// <summary>
/// An expense category. Top-level categories group <see cref="Subcategories"/>.
/// </summary>
/// <remarks>
/// Expenses must use a subcategory, not a top-level category. For the top-level category itself, use its
/// subcategory named "Other".
/// </remarks>
public sealed record Category
{
    /// <summary>The category's ID.</summary>
    public required long Id { get; init; }

    /// <summary>The name, for example <c>Cleaning</c>.</summary>
    public required string Name { get; init; }

    /// <summary>The default icon.</summary>
    public Uri? Icon { get; init; }

    /// <summary>The icon in other styles and sizes, if Splitwise returned them.</summary>
    public CategoryIcons? IconTypes { get; init; }

    /// <summary>The subcategories. Empty for a subcategory.</summary>
    public IReadOnlyList<Category> Subcategories { get; init; } = [];
}
