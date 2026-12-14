namespace Splitwise;

/// <summary>
/// The Splitwise API, grouped like the API documentation.
/// </summary>
/// <remarks>
/// Implemented by <see cref="SplitwiseClient"/>. Depend on this interface to replace the client in your own tests.
/// </remarks>
public interface ISplitwiseClient
{
    /// <summary>Users: the authenticated user and other users.</summary>
    IUsersClient Users { get; }
}
