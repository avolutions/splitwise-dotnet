namespace Splitwise.Models;

/// <summary>
/// An entry in the activity feed of the authenticated user.
/// </summary>
public sealed record Notification
{
    /// <summary>The notification's ID.</summary>
    public required long Id { get; init; }

    /// <summary>What the notification is about.</summary>
    public NotificationType Type { get; init; }

    /// <summary>Splitwise's type number, also for types this library does not know yet.</summary>
    public int RawType { get; init; }

    /// <summary>When the notification was created.</summary>
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>The ID of the user who caused the notification.</summary>
    public long? CreatedBy { get; init; }

    /// <summary>What the notification refers to, if anything.</summary>
    public NotificationSource? Source { get; init; }

    /// <summary>An image to show next to the notification.</summary>
    public Uri? ImageUrl { get; init; }

    /// <summary>How to crop <see cref="ImageUrl"/>.</summary>
    public NotificationImageShape ImageShape { get; init; }

    /// <summary>
    /// The text as HTML. Splitwise only uses the <c>strong</c>, <c>strike</c>, <c>small</c>, <c>br</c> and
    /// <c>font color</c> tags. Treat it as untrusted HTML when you display it.
    /// </summary>
    public required string Content { get; init; }
}
