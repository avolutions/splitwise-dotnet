namespace Splitwise.Models;

/// <summary>
/// A Splitwise user.
/// </summary>
public record User
{
    /// <summary>The user's ID.</summary>
    public required long Id { get; init; }

    /// <summary>The first name.</summary>
    public required string FirstName { get; init; }

    /// <summary>The last name, if the user set one.</summary>
    public string? LastName { get; init; }

    /// <summary>The email address. Splitwise only returns it for users you share a group or friendship with.</summary>
    public string? Email { get; init; }

    /// <summary>Whether the user has a Splitwise account or was only invited.</summary>
    public RegistrationStatus RegistrationStatus { get; init; }

    /// <summary>The profile picture in several sizes, if Splitwise returned it.</summary>
    public UserPicture? Picture { get; init; }

    /// <summary>True if the user uploaded their own picture instead of using the default avatar.</summary>
    public bool CustomPicture { get; init; }
}
