namespace Splitwise.Models;

/// <summary>
/// A currency Splitwise supports.
/// </summary>
public sealed record Currency
{
    /// <summary>
    /// The code, mostly ISO 4217, for example <c>BRL</c>. Splitwise sometimes uses pending or colloquial codes,
    /// such as <c>BTC</c>.
    /// </summary>
    public required string CurrencyCode { get; init; }

    /// <summary>The symbol, for example <c>R$</c>.</summary>
    public required string Unit { get; init; }
}
