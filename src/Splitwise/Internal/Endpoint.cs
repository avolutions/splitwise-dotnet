using System.Globalization;
using System.Text;

namespace Splitwise.Internal;

/// <summary>
/// One endpoint of the Splitwise API: the HTTP method and the path exactly as the spec writes it.
/// </summary>
internal sealed record Endpoint(HttpMethod Method, string Path)
{
    /// <summary>
    /// Creates a request with a URI relative to the base address, for example <c>get_user/42</c> or
    /// <c>get_comments?expense_id=42</c>.
    /// </summary>
    /// <param name="id">The value for the <c>{id}</c> path parameter, if the path has one.</param>
    /// <param name="content">The request body, if any.</param>
    /// <param name="query">Query parameters, already formatted as text. Pairs with a null value are left out.</param>
    public HttpRequestMessage CreateRequest(
        long? id = null,
        HttpContent? content = null,
        IEnumerable<KeyValuePair<string, string?>>? query = null)
    {
        var path = new StringBuilder(Path.TrimStart('/'));
        if (Path.Contains("{id}", StringComparison.Ordinal))
        {
            var value = id ?? throw new ArgumentNullException(nameof(id), $"{Path} needs an id.");
            path.Replace("{id}", value.ToString(CultureInfo.InvariantCulture));
        }

        var separator = '?';
        foreach (var (name, value) in query ?? [])
        {
            if (value is not null)
            {
                path.Append(separator).Append(Uri.EscapeDataString(name)).Append('=').Append(Uri.EscapeDataString(value));
                separator = '&';
            }
        }

        var request = new HttpRequestMessage(Method, new Uri(path.ToString(), UriKind.Relative)) { Content = content };
        request.Options.Set(SplitwiseTelemetry.EndpointKey, this);
        return request;
    }

    public override string ToString() => $"{Method} {Path}";
}
