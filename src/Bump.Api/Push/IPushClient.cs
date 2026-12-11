namespace Bump.Api.Push;

/// <summary>
/// Sends an alert to the alert contact's phone. Alerts go by push rather than email because Bump
/// is how a failed mail service gets noticed, so the alert path must not depend on mail.
/// </summary>
public interface IPushClient
{
    Task SendAsync(PushMessage message, CancellationToken ct = default);
}

public sealed class PushMessage
{
    public required string Title { get; init; }
    public required string Message { get; init; }
    public PushPriority Priority { get; init; } = PushPriority.Normal;

    /// <summary>A link shown under the message, such as a problem's detail page.</summary>
    public string? Url { get; init; }

    /// <summary>The link's text. Pushover shows the bare address when this is empty.</summary>
    public string? UrlTitle { get; init; }
}

/// <summary>Pushover's priorities. High sounds an alert even during the phone's quiet hours.</summary>
public enum PushPriority
{
    Normal = 0,
    High = 1,
}
