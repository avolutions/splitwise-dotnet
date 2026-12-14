namespace Splitwise.Models;

/// <summary>
/// How often an expense recurs.
/// </summary>
public enum RepeatInterval
{
    /// <summary>A value this version of the library does not know, or no value.</summary>
    Unknown = 0,

    /// <summary>The expense does not recur.</summary>
    Never,

    /// <summary>Every week.</summary>
    Weekly,

    /// <summary>Every two weeks.</summary>
    Fortnightly,

    /// <summary>Every month.</summary>
    Monthly,

    /// <summary>Every year.</summary>
    Yearly,
}
