using Splitwise.Internal.Json;
using Splitwise.Internal.Mapping;
using Splitwise.Models;

namespace Splitwise.Internal;

internal sealed class OtherClient(SplitwiseTransport transport) : IOtherClient
{
    public async Task<IReadOnlyList<Currency>> GetCurrenciesAsync(CancellationToken cancellationToken = default)
    {
        var response = await transport.SendAsync(
            () => Endpoints.Other.GetCurrencies.CreateRequest(),
            SplitwiseJsonContext.Default.GetCurrenciesResponse,
            cancellationToken).ConfigureAwait(false);
        return response.Currencies?.Select(OtherMapper.ToModel).ToList() ?? [];
    }

    public async Task<IReadOnlyList<Category>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        var response = await transport.SendAsync(
            () => Endpoints.Other.GetCategories.CreateRequest(),
            SplitwiseJsonContext.Default.GetCategoriesResponse,
            cancellationToken).ConfigureAwait(false);
        return response.Categories?.Select(OtherMapper.ToModel).ToList() ?? [];
    }
}
