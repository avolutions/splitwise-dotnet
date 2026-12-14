namespace Splitwise.Models;

/// <summary>
/// Whether a user has a Splitwise account.
/// </summary>
public enum RegistrationStatus
{
    /// <summary>A value this version of the library does not know, or no value.</summary>
    Unknown = 0,

    /// <summary>The user signed up and confirmed their account.</summary>
    Confirmed,

    /// <summary>A placeholder user created by someone else, without an account.</summary>
    Dummy,

    /// <summary>The user was invited but has not signed up yet.</summary>
    Invited,
}
