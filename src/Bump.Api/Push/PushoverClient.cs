using System.Globalization;
using Polly;
using Polly.Retry;

namespace Bump.Api.Push;

/// <summary>
/// <c>Bump:Worker:Alerts:Pushover</c>. The application token belongs to the application registered
/// for Bump at pushover.net. The user key names the person, or the delivery group, who receives
/// the alerts.
/// </summary>
public sealed class PushoverOptions
{
    public string AppToken { get; set; } = "";
    public string UserKey { get; set; } = "";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(AppToken) && !string.IsNullOrWhiteSpace(UserKey);
}

public sealed class PushoverClient : IPushClient
{
    public const string Endpoint = "https://api.pushover.net/1/messages.json";

    // Pushover refuses a message whose fields are longer than these, so the client shortens them.
    public const int MaxTitle = 250;
    public const int MaxMessage = 1024;
    public const int MaxUrl = 512;
    public const int MaxUrlTitle = 100;

    // Pushover asks clients to wait at least 5 seconds before retrying a server error. A 4xx
    // answer means the request itself is wrong, so it is not retried.
    private static readonly AsyncRetryPolicy<HttpResponseMessage> Retry =
        Policy<HttpResponseMessage>
            .Handle<HttpRequestException>()
            .OrResult(r => (int)r.StatusCode >= 500)
            .WaitAndRetryAsync(3, attempt => TimeSpan.FromSeconds(5 * Math.Pow(2, attempt - 1)));

    private readonly HttpClient _http;
    private readonly PushoverOptions _options;
    private readonly ILogger<PushoverClient> _logger;

    public PushoverClient(HttpClient http, PushoverOptions options, ILogger<PushoverClient> logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    public async Task SendAsync(PushMessage message, CancellationToken ct = default)
    {
        if (!_options.IsConfigured)
        {
            _logger.LogInformation("Skipping push (Pushover not configured): title={Title}",
                message.Title);
            return;
        }

        var fields = Fields(message);
        var resp = await Retry.ExecuteAsync(async token =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
            {
                Content = new FormUrlEncodedContent(fields),
            };
            return await _http.SendAsync(request, token);
        }, ct);

        if (!resp.IsSuccessStatusCode)
        {
            // Pushover's error body names the bad field ("token": "invalid") without echoing
            // its value, so it is safe to log.
            var body = await resp.Content.ReadAsStringAsync(ct);
            _logger.LogError("Pushover rejected the push: {Status} {Body}",
                (int)resp.StatusCode, body);
            resp.EnsureSuccessStatusCode();
        }
    }

    private List<KeyValuePair<string, string>> Fields(PushMessage message)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("token", _options.AppToken.Trim()),
            new("user", _options.UserKey.Trim()),
            new("title", Shorten(message.Title, MaxTitle)),
            new("message", Shorten(message.Message, MaxMessage)),
            new("priority", ((int)message.Priority).ToString(CultureInfo.InvariantCulture)),
        };

        // A link Pushover would refuse is left off rather than shortened into a broken one.
        if (!string.IsNullOrWhiteSpace(message.Url) && message.Url.Length <= MaxUrl)
        {
            fields.Add(new("url", message.Url));
            if (!string.IsNullOrWhiteSpace(message.UrlTitle))
            {
                fields.Add(new("url_title", Shorten(message.UrlTitle, MaxUrlTitle)));
            }
        }

        return fields;
    }

    private static string Shorten(string value, int max) =>
        value.Length <= max ? value : string.Concat(value.AsSpan(0, max - 3), "...");
}
