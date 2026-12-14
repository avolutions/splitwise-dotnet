using System.Globalization;
using System.Net.Http.Json;
using Splitwise.Internal.Json;
using Splitwise.Internal.Mapping;
using Splitwise.Models;

namespace Splitwise.Internal;

internal sealed class CommentsClient(SplitwiseTransport transport) : ICommentsClient
{
    public async Task<IReadOnlyList<Comment>> ListAsync(long expenseId, CancellationToken cancellationToken = default)
    {
        KeyValuePair<string, string?>[] query = [new("expense_id", expenseId.ToString(CultureInfo.InvariantCulture))];
        var response = await transport.SendAsync(
            () => Endpoints.Comments.List.CreateRequest(query: query),
            SplitwiseJsonContext.Default.GetCommentsResponse,
            cancellationToken).ConfigureAwait(false);
        return response.Comments?.Select(CommentMapper.ToModel).ToList() ?? [];
    }

    public async Task<Comment> CreateAsync(long expenseId, string content, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        var body = new Generated.CreateCommentRequest { Expense_id = expenseId, Content = content };

        var response = await transport.SendAsync(
            () => Endpoints.Comments.Create.CreateRequest(content: JsonContent.Create(body, SplitwiseJsonContext.Default.CreateCommentRequest)),
            SplitwiseJsonContext.Default.CreateCommentResponse,
            cancellationToken).ConfigureAwait(false);
        return CommentMapper.ToModel(response.Comment ?? throw MappingErrors.Missing("response", "comment"));
    }

    public async Task<Comment> DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        var response = await transport.SendAsync(
            () => Endpoints.Comments.Delete.CreateRequest(id),
            SplitwiseJsonContext.Default.DeleteCommentResponse,
            cancellationToken).ConfigureAwait(false);
        return CommentMapper.ToModel(response.Comment ?? throw MappingErrors.Missing("response", "comment"));
    }
}
