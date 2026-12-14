using System.Globalization;
using System.Runtime.CompilerServices;
using Splitwise.Internal.Json;
using Splitwise.Internal.Mapping;
using Splitwise.Models;

namespace Splitwise.Internal;

internal sealed class ExpensesClient(SplitwiseTransport transport) : IExpensesClient
{
    private const int DefaultPageSize = 100;

    public Task<IReadOnlyList<Expense>> ListAsync(ExpenseQuery? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new ExpenseQuery();
        Validate(query, nameof(query));
        return ListPageAsync(query, cancellationToken);
    }

    public IAsyncEnumerable<Expense> ListAllAsync(ExpenseQuery? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new ExpenseQuery();
        Validate(query, nameof(query));
        if (query.Limit is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(query), query.Limit, "The page size (Limit) must be positive.");
        }

        // Validated here, so invalid arguments throw on the call, not on the first MoveNextAsync.
        return ListAllCoreAsync(query with { Limit = query.Limit ?? DefaultPageSize, Offset = query.Offset ?? 0 }, cancellationToken);
    }

    public async Task<Expense> GetAsync(long id, CancellationToken cancellationToken = default)
    {
        var response = await transport.SendAsync(
            () => Endpoints.Expenses.Get.CreateRequest(id),
            SplitwiseJsonContext.Default.GetExpenseResponse,
            cancellationToken).ConfigureAwait(false);
        return ExpenseMapper.ToModel(response.Expense ?? throw MappingErrors.Missing("response", "expense"));
    }

    public async Task<Expense> CreateAsync(ExpenseRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var body = ExpenseRequestMapper.ToBody(request);

        // Errors arrive as HTTP 200 with a non-empty "errors" object; the transport turns that into an exception.
        var response = await transport.SendAsync(
            () => Endpoints.Expenses.Create.CreateRequest(content: JsonBody.Create(body)),
            SplitwiseJsonContext.Default.CreateExpenseResponse,
            cancellationToken).ConfigureAwait(false);
        return SingleExpense(response.Expenses);
    }

    public async Task<Expense> UpdateAsync(long id, ExpenseUpdate update, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        var body = ExpenseRequestMapper.ToBody(update);

        var response = await transport.SendAsync(
            () => Endpoints.Expenses.Update.CreateRequest(id, JsonBody.Create(body)),
            SplitwiseJsonContext.Default.UpdateExpenseResponse,
            cancellationToken).ConfigureAwait(false);
        return SingleExpense(response.Expenses);
    }

    // A failure arrives as HTTP 200 with "success": false; the transport turns that into an exception.
    public Task DeleteAsync(long id, CancellationToken cancellationToken = default) =>
        transport.SendAsync(() => Endpoints.Expenses.Delete.CreateRequest(id), cancellationToken);

    public Task UndeleteAsync(long id, CancellationToken cancellationToken = default) =>
        transport.SendAsync(() => Endpoints.Expenses.Undelete.CreateRequest(id), cancellationToken);

    private async IAsyncEnumerable<Expense> ListAllCoreAsync(ExpenseQuery query, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var pageSize = query.Limit!.Value;
        var offset = query.Offset!.Value;
        while (true)
        {
            // Checked before each page, so canceling while enumerating stops before the next request.
            cancellationToken.ThrowIfCancellationRequested();
            var page = await ListPageAsync(query with { Offset = offset }, cancellationToken).ConfigureAwait(false);
            foreach (var expense in page)
            {
                yield return expense;
            }

            if (page.Count < pageSize)
            {
                yield break;
            }
            offset += page.Count;
        }
    }

    private async Task<IReadOnlyList<Expense>> ListPageAsync(ExpenseQuery query, CancellationToken cancellationToken)
    {
        var parameters = ToQuery(query);
        var response = await transport.SendAsync(
            () => Endpoints.Expenses.List.CreateRequest(query: parameters),
            SplitwiseJsonContext.Default.GetExpensesResponse,
            cancellationToken).ConfigureAwait(false);
        return response.Expenses?.Select(ExpenseMapper.ToModel).ToList() ?? [];
    }

    // Create and update answer with a list of expenses; it holds the one expense that was written.
    private static Expense SingleExpense(List<Generated.Expense>? expenses) => expenses switch
    {
        [var expense] => ExpenseMapper.ToModel(expense),
        null or [] => throw MappingErrors.Missing("response", "expenses"),
        _ => throw new SplitwiseApiException(
            $"Splitwise returned {expenses.Count} expenses where one was expected.", System.Net.HttpStatusCode.OK),
    };

    private static KeyValuePair<string, string?>[] ToQuery(ExpenseQuery query) =>
    [
        new("group_id", Format(query.GroupId)),
        new("friend_id", Format(query.FriendId)),
        new("dated_after", Format(query.DatedAfter)),
        new("dated_before", Format(query.DatedBefore)),
        new("updated_after", Format(query.UpdatedAfter)),
        new("updated_before", Format(query.UpdatedBefore)),
        new("limit", Format(query.Limit)),
        new("offset", Format(query.Offset)),
    ];

    private static string? Format(long? value) => value?.ToString(CultureInfo.InvariantCulture);

    private static string? Format(DateTimeOffset? value) => value is { } date ? SplitwiseFormat.FormatDateTime(date) : null;

    private static void Validate(ExpenseQuery query, string paramName)
    {
        if (query.Limit is < 0)
        {
            throw new ArgumentOutOfRangeException(paramName, query.Limit, "Limit must not be negative.");
        }
        if (query.Offset is < 0)
        {
            throw new ArgumentOutOfRangeException(paramName, query.Offset, "Offset must not be negative.");
        }
    }
}
