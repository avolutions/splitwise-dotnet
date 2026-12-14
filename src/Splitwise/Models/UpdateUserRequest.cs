namespace Splitwise.Models;

/// <summary>
/// Changes to a user. Only the properties you set are sent; the others stay unchanged.
/// </summary>
public sealed record UpdateUserRequest
{
    /// <summary>The new first name.</summary>
    public string? FirstName { get; init; }

    /// <summary>The new last name.</summary>
    public string? LastName { get; init; }

    /// <summary>The new email address.</summary>
    public string? Email { get; init; }

    /// <summary>The new password.</summary>
    public string? Password { get; init; }

    /// <summary>The new language as an ISO 639-1 code, for example <c>en</c>.</summary>
    public string? Locale { get; init; }

    /// <summary>The new default currency as an ISO 4217 code, for example <c>EUR</c>.</summary>
    public string? DefaultCurrency { get; init; }
}
