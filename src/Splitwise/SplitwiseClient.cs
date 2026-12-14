using Splitwise.Internal;

namespace Splitwise;

/// <summary>
/// The client for the Splitwise API.
/// </summary>
/// <remarks>
/// The client is thread-safe. Create one and reuse it, for example as a singleton.
/// </remarks>
public sealed class SplitwiseClient : ISplitwiseClient, IDisposable
{
    private static readonly TimeSpan PooledConnectionLifetime = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Creates a client that authenticates with a personal API key.
    /// </summary>
    /// <param name="apiKey">The API key from <c>https://secure.splitwise.com/apps</c>.</param>
    /// <exception cref="ArgumentException"><paramref name="apiKey"/> is null, empty or white space.</exception>
    public SplitwiseClient(string apiKey)
        : this(new SplitwiseClientOptions { ApiKey = apiKey })
    {
    }

    /// <summary>
    /// Creates a client with its own connection pool, which it disposes in <see cref="Dispose"/>.
    /// </summary>
    /// <param name="options">The settings. They are validated and copied; later changes have no effect.</param>
    /// <exception cref="ArgumentException">The options are invalid, see <see cref="SplitwiseClientOptions.Validate"/>.</exception>
    public SplitwiseClient(SplitwiseClientOptions options)
        : this(ValidateAndReturn(options), new SocketsHttpHandler { PooledConnectionLifetime = PooledConnectionLifetime })
    {
    }

    /// <summary>
    /// Creates a client that sends requests through an <see cref="HttpClient"/> you own and dispose yourself.
    /// </summary>
    /// <param name="httpClient">
    /// The HTTP client to use. Its handlers run after this client's authentication. Its <see cref="HttpClient.BaseAddress"/>
    /// is not used: requests go to <see cref="SplitwiseClientOptions.BaseAddress"/>. Both its
    /// <see cref="HttpClient.Timeout"/> and <see cref="SplitwiseClientOptions.Timeout"/> apply.
    /// </param>
    /// <param name="options">The settings. They are validated and copied; later changes have no effect.</param>
    /// <exception cref="ArgumentNullException"><paramref name="httpClient"/> is null.</exception>
    /// <exception cref="ArgumentException">The options are invalid, see <see cref="SplitwiseClientOptions.Validate"/>.</exception>
    public SplitwiseClient(HttpClient httpClient, SplitwiseClientOptions options)
        : this(ValidateAndReturn(options), new HttpClientAdapter(httpClient ?? throw new ArgumentNullException(nameof(httpClient))))
    {
    }

    /// <summary>
    /// Creates a client that sends through <paramref name="innerHandler"/> and disposes it with the client.
    /// Used by the public constructors and by tests.
    /// </summary>
    internal SplitwiseClient(SplitwiseClientOptions options, HttpMessageHandler innerHandler)
    {
        options.Validate();
        Transport = new SplitwiseTransport(options, innerHandler);
        Users = new UsersClient(Transport);
        Groups = new GroupsClient(Transport);
        Friends = new FriendsClient(Transport);
        Expenses = new ExpensesClient(Transport);
        Comments = new CommentsClient(Transport);
        Notifications = new NotificationsClient(Transport);
        Other = new OtherClient(Transport);
    }

    internal SplitwiseTransport Transport { get; }

    /// <inheritdoc />
    public IUsersClient Users { get; }

    /// <inheritdoc />
    public IGroupsClient Groups { get; }

    /// <inheritdoc />
    public IFriendsClient Friends { get; }

    /// <inheritdoc />
    public IExpensesClient Expenses { get; }

    /// <inheritdoc />
    public ICommentsClient Comments { get; }

    /// <inheritdoc />
    public INotificationsClient Notifications { get; }

    /// <inheritdoc />
    public IOtherClient Other { get; }

    /// <summary>
    /// Releases the connection pool if the client created it. An <see cref="HttpClient"/> passed to the constructor
    /// is not disposed.
    /// </summary>
    public void Dispose() => Transport.Dispose();

    private static SplitwiseClientOptions ValidateAndReturn(SplitwiseClientOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        return options;
    }
}
