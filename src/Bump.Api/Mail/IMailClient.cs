namespace Bump.Api.Mail;

/// <summary>
/// Sends Bump's email through Clip, Threadwork's mail broker. Clip sends each email through its
/// own courier and keeps the outcome, so Bump holds no mail-service credential of its own.
/// </summary>
public interface IMailClient
{
    /// <summary>
    /// Sends one email to one person as a dispatch of one. Clip answers while the request
    /// waits, so this throws when Clip refuses the dispatch or cannot send the email, and the
    /// caller can tell the person it did not go.
    /// </summary>
    Task SendAsync(MailMessage message, CancellationToken ct = default);

    /// <summary>
    /// Sends emails of one kind as one dispatch, each to its own person with its own wording.
    /// This throws when Clip refuses the dispatch. A single delivery that fails is logged
    /// instead, because everyone else's email still went.
    /// </summary>
    Task SendAllAsync(IReadOnlyList<MailMessage> messages, CancellationToken ct = default);
}

/// <summary>
/// One email to one person. The tag names the kind of email, such as <c>PasswordReset</c>, and
/// Clip shows it beside the dispatch.
/// </summary>
public sealed class MailMessage
{
    public required string To { get; init; }
    public required string Subject { get; init; }
    public required string Text { get; init; }
    public string? Html { get; init; }
    public required string Tag { get; init; }
}
