namespace Splitwise.Models;

/// <summary>
/// How to crop a notification's image.
/// </summary>
public enum NotificationImageShape
{
    /// <summary>A value this version of the library does not know, or no value.</summary>
    Unknown = 0,

    /// <summary>Show the image as a square.</summary>
    Square,

    /// <summary>Show the image as a circle.</summary>
    Circle,
}
