using Splitwise.Models;

namespace Splitwise;

/// <summary>
/// Other: currencies and categories, the values expenses can use.
/// </summary>
public interface IOtherClient
{
    /// <summary>
    /// Lists the currencies Splitwise supports (<c>GET /get_currencies</c>).
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The currencies.</returns>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<IReadOnlyList<Currency>> GetCurrenciesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the expense categories, each with its subcategories (<c>GET /get_categories</c>).
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>The top-level categories.</returns>
    /// <exception cref="SplitwiseApiException">Splitwise rejected the request.</exception>
    Task<IReadOnlyList<Category>> GetCategoriesAsync(CancellationToken cancellationToken = default);
}
