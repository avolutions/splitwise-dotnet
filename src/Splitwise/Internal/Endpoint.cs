namespace Splitwise.Internal;

/// <summary>
/// One endpoint of the Splitwise API: the HTTP method and the path exactly as the spec writes it.
/// </summary>
internal sealed record Endpoint(HttpMethod Method, string Path)
{
    /// <summary>
    /// Creates a request with a URI relative to the base address, for example <c>get_user/42</c>.
    /// </summary>
    /// <param name="id">The value for the <c>{id}</c> path parameter, if the path has one.</param>
    /// <param name="content">The request body, if any.</param>
    public HttpRequestMessage CreateRequest(long? id = null, HttpContent? content = null)
    {
        var path = Path.TrimStart('/');
        if (path.Contains("{id}", StringComparison.Ordinal))
        {
            path = path.Replace("{id}", (id ?? throw new ArgumentNullException(nameof(id), $"{Path} needs an id.")).ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }

        return new HttpRequestMessage(Method, new Uri(path, UriKind.Relative)) { Content = content };
    }

    public override string ToString() => $"{Method} {Path}";
}
