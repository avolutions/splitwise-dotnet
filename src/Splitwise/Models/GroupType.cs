namespace Splitwise.Models;

/// <summary>
/// What a group is used for.
/// </summary>
public enum GroupType
{
    /// <summary>A value this version of the library does not know, or no value.</summary>
    Unknown = 0,

    /// <summary>A household. Splitwise recommends this over <see cref="Apartment"/> and <see cref="House"/>.</summary>
    Home,

    /// <summary>A trip.</summary>
    Trip,

    /// <summary>A couple.</summary>
    Couple,

    /// <summary>Anything else.</summary>
    Other,

    /// <summary>An apartment. Prefer <see cref="Home"/>.</summary>
    Apartment,

    /// <summary>A house. Prefer <see cref="Home"/>.</summary>
    House,
}
