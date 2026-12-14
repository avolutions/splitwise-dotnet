namespace Splitwise.Models;

/// <summary>
/// The authenticated user, with the settings only they can see.
/// </summary>
public sealed record CurrentUser : User
{
    /// <summary>When the user last read their notifications.</summary>
    public DateTimeOffset? NotificationsRead { get; init; }

    /// <summary>The number of notifications since <see cref="NotificationsRead"/>.</summary>
    public int NotificationsCount { get; init; }

    /// <summary>
    /// Email notification preferences by Splitwise's setting name, for example <c>added_as_friend</c>.
    /// </summary>
    public IReadOnlyDictionary<string, bool> NotificationSettings { get; init; } = new Dictionary<string, bool>();

    /// <summary>The default currency as an ISO 4217 code, for example <c>EUR</c>.</summary>
    public string? DefaultCurrency { get; init; }

    /// <summary>The language as an ISO 639-1 code, for example <c>en</c>.</summary>
    public string? Locale { get; init; }
}
