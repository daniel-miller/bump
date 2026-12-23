namespace Bump.Api.Mail.MailTemplates;

public static class SubscriberConfirm
{
    public static MailMessage Build(string toEmail, string boardName, string confirmUrl, string unsubscribeUrl)
    {
        var text = $"""
            Confirm your subscription to {boardName}:

            {confirmUrl}

            You will receive outage and announcement notifications for this
            status board until you unsubscribe:

            {unsubscribeUrl}
            """;
        return new MailMessage
        {
            To = toEmail,
            Subject = $"Confirm your subscription to {boardName}",
            Text = text,
            Tag = "SubscriberConfirm"
        };
    }
}

/// <summary>Sent when an operator subscribes an address on the owner page, in place of
/// the confirmation a self sign-up gets, so the person knows why the emails arrive.</summary>
public static class SubscriberAdded
{
    public static MailMessage Build(string toEmail, string boardName, string boardUrl, string unsubscribeUrl)
    {
        var text = $"""
            You have been subscribed to status updates for {boardName}.

            An operator added this address. You will receive an email when a
            service on the board has an outage, another when it recovers, and
            announcements the board sends to subscribers.

            Status board: {boardUrl}

            To stop these emails, unsubscribe:

            {unsubscribeUrl}
            """;
        return new MailMessage
        {
            To = toEmail,
            Subject = $"You are subscribed to {boardName} status updates",
            Text = text,
            Tag = "SubscriberAdded"
        };
    }
}

public static class OutageOpened
{
    public static MailMessage Build(string toEmail, string boardName, string title, string status, string startedAt, string unsubscribeUrl)
    {
        var text = $"""
            Outage opened on {boardName}: {title}

            Status:  {status}
            Started: {startedAt}

            Manage notifications: {unsubscribeUrl}
            """;
        return new MailMessage
        {
            To = toEmail,
            Subject = $"[{boardName}] Outage: {title}",
            Text = text,
            Tag = "OutageOpened"
        };
    }
}

public static class OutageResolved
{
    public static MailMessage Build(
        string toEmail, string boardName, string title, string startedAt, string resolvedAt, string downFor,
        string unsubscribeUrl)
    {
        var text = $"""
            Outage resolved on {boardName}: {title}

            Started:  {startedAt}
            Resolved: {resolvedAt}
            Down for: {downFor}

            Manage notifications: {unsubscribeUrl}
            """;
        return new MailMessage
        {
            To = toEmail,
            Subject = $"[{boardName}] Resolved: {title}",
            Text = text,
            Tag = "OutageResolved"
        };
    }
}

/// <summary>An outage's length for an email or a push: "under a minute", "41 min", "3 h 41 min",
/// "2 d 5 h". Whole units only; the message also carries the exact start and end.</summary>
public static class OutageDuration
{
    public static string Describe(TimeSpan duration)
    {
        if (duration < TimeSpan.FromMinutes(1)) return "under a minute";
        if (duration < TimeSpan.FromHours(1)) return $"{(int)duration.TotalMinutes} min";
        if (duration < TimeSpan.FromDays(1))
            return duration.Minutes == 0 ? $"{(int)duration.TotalHours} h" : $"{(int)duration.TotalHours} h {duration.Minutes} min";
        return duration.Hours == 0 ? $"{(int)duration.TotalDays} d" : $"{(int)duration.TotalDays} d {duration.Hours} h";
    }
}

public static class AnnouncementPublished
{
    public static MailMessage Build(string toEmail, string boardName, string title, string content, string unsubscribeUrl)
    {
        var text = $"""
            Announcement on {boardName}: {title}

            {content}

            Manage notifications: {unsubscribeUrl}
            """;
        return new MailMessage
        {
            To = toEmail,
            Subject = $"[{boardName}] {title}",
            Text = text,
            Tag = "AnnouncementPublished"
        };
    }
}
