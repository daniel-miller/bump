using System.Net.Http.Headers;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Polly;
using Polly.Retry;

namespace Bump.Api.Mail;

/// <summary>
/// <c>Bump:Clip</c>. Clip issues Bump's key to its client <c>bump</c>, and grants that client
/// the sending domain. An empty <see cref="BaseUrl"/> switches email off, so a clone without
/// Clip still runs.
/// </summary>
public sealed class ClipOptions
{
    /// <summary>Clip's API address, such as https://clip.cmds.app/api.</summary>
    public string BaseUrl { get; set; } = "";

    /// <summary>The key Clip issued to the client <c>bump</c>.</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>The sending domain Clip granted Bump, such as mail.danielmiller.ca.</summary>
    public string Domain { get; set; } = "";

    /// <summary>The From address, with or without a name, such as
    /// <c>Bump &lt;bump@mail.danielmiller.ca&gt;</c>.</summary>
    public string From { get; set; } = "";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(BaseUrl);

    /// <summary>
    /// What is wrong with settings that name Clip. A half-set Clip should stop the app at
    /// startup, not fail on the first password reset someone asks for.
    /// </summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (!IsConfigured)
            return problems;

        // Plain http is allowed only to this machine, for a local Clip during development.
        if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && !uri.IsLoopback))
            problems.Add("Bump:Clip:BaseUrl must be an https address, such as https://clip.cmds.app/api.");
        if (string.IsNullOrWhiteSpace(ApiKey))
            problems.Add("Bump:Clip:ApiKey is empty.");
        if (string.IsNullOrWhiteSpace(Domain))
            problems.Add("Bump:Clip:Domain is empty.");
        if (!MailAddress.TryCreate(From, out var from))
            problems.Add("Bump:Clip:From is not an email address.");
        else if (!string.IsNullOrWhiteSpace(Domain)
            && !from.Host.Equals(Domain.Trim(), StringComparison.OrdinalIgnoreCase))
            problems.Add($"Bump:Clip:From must be an address at {Domain.Trim()}, the sending domain.");

        return problems;
    }
}

public sealed class ClipMailClient : IMailClient
{
    // Clip limits a dispatch's label to 200 characters.
    public const int MaxLabel = 200;

    // Clip stores a dispatch under the id Bump gives it. The same id with the same content
    // answers with the dispatch Clip already holds, so a request repeated after a server error
    // or a lost connection sends nothing twice. A 4xx answer means the request itself is wrong,
    // so it is not retried.
    private static readonly AsyncRetryPolicy<HttpResponseMessage> Retry =
        Policy<HttpResponseMessage>
            .Handle<HttpRequestException>()
            .OrResult(r => (int)r.StatusCode >= 500)
            .WaitAndRetryAsync(3, attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)));

    // The statuses that mean Clip did not hand the email to its courier and will not.
    private static readonly HashSet<string> NotSent =
        new(StringComparer.OrdinalIgnoreCase) { "rejected", "failed", "cancelled" };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _http;
    private readonly ClipOptions _options;
    private readonly ILogger<ClipMailClient> _logger;

    public ClipMailClient(HttpClient http, ClipOptions options, ILogger<ClipMailClient> logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    public async Task SendAsync(MailMessage message, CancellationToken ct = default)
    {
        if (!_options.IsConfigured)
        {
            _logger.LogInformation("Skipping {Tag} email to {To} (Clip is not configured)",
                message.Tag, message.To);
            return;
        }

        var result = (await DispatchAsync(message.Tag, [message], ct)).SingleOrDefault();
        var status = result?.Status ?? "unknown";
        if (NotSent.Contains(status))
            throw new InvalidOperationException(
                $"Clip did not send the {message.Tag} email to {message.To}: the delivery is {status}.");

        _logger.LogInformation("{Tag} email to {To}: handed to Clip ({Status})",
            message.Tag, message.To, status);
    }

    public async Task SendAllAsync(IReadOnlyList<MailMessage> messages, CancellationToken ct = default)
    {
        if (messages.Count == 0)
            return;

        var tag = messages[0].Tag;
        if (messages.Any(m => m.Tag != tag))
            throw new ArgumentException(
                "A dispatch carries one kind of email, and these messages have different tags.",
                nameof(messages));

        if (!_options.IsConfigured)
        {
            _logger.LogInformation("Skipping {Count} {Tag} emails (Clip is not configured)",
                messages.Count, tag);
            return;
        }

        // Every subscriber of one board gets the same subject, so it names the dispatch well.
        var results = await DispatchAsync(messages[0].Subject, messages, ct);

        var counts = string.Join(", ", results
            .GroupBy(r => r.Status ?? "unknown")
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => $"{g.Count()} {g.Key}"));
        _logger.LogInformation("{Tag} dispatch of {Count} emails handed to Clip: {Counts}",
            tag, messages.Count, counts);

        var notSent = results.Where(r => NotSent.Contains(r.Status ?? "")).ToList();
        if (notSent.Count > 0)
        {
            var addresses = messages
                .Zip(results, (m, r) => (m.To, r.Status))
                .Where(x => NotSent.Contains(x.Status ?? ""))
                .Select(x => $"{x.To} ({x.Status})");
            _logger.LogWarning("Clip did not send {Count} of the {Tag} emails: {Addresses}",
                notSent.Count, tag, string.Join(", ", addresses));
        }
    }

    // Hands the messages to Clip as one sealed dispatch, which Clip sends while the request waits
    // when it has at most 100 recipients. The results come back in the order of the messages.
    private async Task<IReadOnlyList<DeliveryResult>> DispatchAsync(
        string label, IReadOnlyList<MailMessage> messages, CancellationToken ct)
    {
        var from = new MailAddress(_options.From);
        var deliveryIds = messages.Select(_ => Guid.CreateVersion7()).ToList();
        var body = JsonSerializer.Serialize(new
        {
            dispatchId = Guid.CreateVersion7(),
            label = label.Length > MaxLabel ? label[..(MaxLabel - 3)] + "..." : label,
            tag = messages[0].Tag,
            @sealed = true,
            sender = new
            {
                domain = _options.Domain.Trim(),
                fromName = string.IsNullOrWhiteSpace(from.DisplayName) ? null : from.DisplayName,
                fromAddress = from.Address,
            },
            recipients = messages.Select((m, i) => new
            {
                deliveryId = deliveryIds[i],
                to = m.To,
                subject = m.Subject,
                text = m.Text,
                html = m.Html,
            }),
        }, Json);

        var endpoint = _options.BaseUrl.TrimEnd('/') + "/dispatches";
        using var resp = await Retry.ExecuteAsync(async token =>
        {
            var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
            return await _http.SendAsync(request, token);
        }, ct);

        var answer = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException(Describe(resp, answer));

        var byId = new Dictionary<Guid, DeliveryResult>();
        using (var doc = JsonDocument.Parse(answer))
        {
            if (doc.RootElement.TryGetProperty("results", out var results)
                && results.ValueKind == JsonValueKind.Array)
            {
                foreach (var r in results.EnumerateArray())
                {
                    if (r.TryGetProperty("deliveryId", out var id) && id.TryGetGuid(out var guid))
                    {
                        var status = r.TryGetProperty("status", out var s) ? s.GetString() : null;
                        byId[guid] = new DeliveryResult(status);
                    }
                }
            }
        }

        // A dispatch over Clip's limit for sending at once comes back without results: the
        // worker sends it, so each delivery is pending.
        return deliveryIds
            .Select(id => byId.TryGetValue(id, out var r) ? r : new DeliveryResult("pending"))
            .ToList();
    }

    // Clip explains a refusal as problem details. The title and detail say what was wrong, and a
    // refused dispatch names each bad field under "errors", which is what tells an operator what
    // to fix.
    private static string Describe(HttpResponseMessage response, string body)
    {
        var summary = $"Clip answered {(int)response.StatusCode} {response.ReasonPhrase}";
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var parts = new List<string>();
            foreach (var name in new[] { "title", "detail" })
            {
                if (root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(value.GetString()))
                    parts.Add(value.GetString()!);
            }

            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                foreach (var field in errors.EnumerateObject())
                {
                    var messages = field.Value.ValueKind == JsonValueKind.Array
                        ? string.Join(" ", field.Value.EnumerateArray().Select(x => x.ToString()))
                        : field.Value.ToString();
                    parts.Add($"{field.Name}: {messages}");
                }
            }

            return parts.Count == 0 ? summary + "." : $"{summary}: {string.Join(" ", parts)}";
        }
        catch (JsonException)
        {
            return summary + ".";
        }
    }

    private sealed record DeliveryResult(string? Status);
}
