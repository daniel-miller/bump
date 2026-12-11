namespace Bump.Api.Push;

// The pushes Bump sends the alert contact. Pushover shows the application's name, Bump, above
// each one, so a title carries no "[Bump]" prefix the way the old alert emails did.

/// <summary>Sent when the prober opens an outage. High priority, so it sounds at night.</summary>
public static class OutageAlert
{
    public static PushMessage Build(string serviceName, string title, string startedAt, string detail) =>
        new()
        {
            Title = $"Outage: {title}",
            Message = $"""
                New outage on {serviceName}: {title}

                Started: {startedAt}
                {detail}
                """,
            Priority = PushPriority.High,
        };
}

/// <summary>The counterpart to <see cref="OutageAlert"/>, sent when the prober resolves an outage
/// it opened.</summary>
public static class OutageRecovered
{
    public static PushMessage Build(
        string serviceName, string title, string startedAt, string resolvedAt, string downFor,
        string detail) =>
        new()
        {
            Title = $"Recovered: {title}",
            Message = $"""
                {serviceName} is responding again: {title}

                Started:  {startedAt}
                Resolved: {resolvedAt}
                Down for: {downFor}
                {detail}
                """,
        };
}

/// <summary>Sent once for each new problem fingerprint a client reports.</summary>
public static class ProblemDigest
{
    public sealed record DigestEntry(
        string Fingerprint,
        string Type,
        string Title,
        string AppHandle,
        string AppName,
        string Environment,
        string EnvironmentName,
        int Occurrences,
        DateTimeOffset LastSeen,
        long LatestProblemKey);

    // The type, app and environment are in the push's title, so the message leaves them out.
    public static PushMessage Build(DigestEntry e, string publicBaseUrl)
    {
        var trimmedBase = (publicBaseUrl ?? "").TrimEnd('/');
        return new PushMessage
        {
            Title = $"{e.Type} in {e.AppHandle} ({e.Environment})",
            Message = $"""
                An unexpected problem occurred in the {e.AppName} application running in the {e.EnvironmentName} environment.

                Title: {e.Title}
                Occurrences: {e.Occurrences}
                Last seen: {e.LastSeen:u}
                Fingerprint: {e.Fingerprint}
                """,
            Url = string.IsNullOrEmpty(trimmedBase)
                ? null
                : $"{trimmedBase}/problems/{e.LatestProblemKey}",
            UrlTitle = "Detailed report",
        };
    }
}
