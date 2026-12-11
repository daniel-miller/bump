using System.Net;
using Bump.Api.Push;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bump.Api.Tests;

// The alert contact hears of outages and problems by push, so a failed mail service cannot
// silence the monitor that reports it.
public class PushoverTests
{
    private static readonly PushoverOptions Configured = new() { AppToken = "app", UserKey = "user" };

    [Fact]
    public async Task A_push_posts_the_token_user_and_message_to_pushover()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK);
        await Client(handler, Configured).SendAsync(new PushMessage
        {
            Title = "Outage: Hub API - unreachable",
            Message = "New outage on Hub API",
            Priority = PushPriority.High,
            Url = "https://bump.example/problems/7",
            UrlTitle = "Detailed report",
        });

        var request = Assert.Single(handler.Requests);
        Assert.Equal(PushoverClient.Endpoint, request.Uri);
        Assert.Equal("app", request.Fields["token"]);
        Assert.Equal("user", request.Fields["user"]);
        Assert.Equal("Outage: Hub API - unreachable", request.Fields["title"]);
        Assert.Equal("New outage on Hub API", request.Fields["message"]);
        Assert.Equal("1", request.Fields["priority"]);
        Assert.Equal("https://bump.example/problems/7", request.Fields["url"]);
        Assert.Equal("Detailed report", request.Fields["url_title"]);
    }

    [Fact]
    public async Task A_long_title_and_message_are_shortened_to_pushovers_limits()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK);
        await Client(handler, Configured).SendAsync(new PushMessage
        {
            Title = new string('t', 400),
            Message = new string('m', 2000),
        });

        var fields = Assert.Single(handler.Requests).Fields;
        Assert.Equal(PushoverClient.MaxTitle, fields["title"].Length);
        Assert.EndsWith("...", fields["title"]);
        Assert.Equal(PushoverClient.MaxMessage, fields["message"].Length);
        Assert.EndsWith("...", fields["message"]);
    }

    [Fact]
    public async Task A_link_pushover_would_refuse_is_left_off()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK);
        await Client(handler, Configured).SendAsync(new PushMessage
        {
            Title = "t",
            Message = "m",
            Url = "https://bump.example/" + new string('x', PushoverClient.MaxUrl),
            UrlTitle = "Detailed report",
        });

        var fields = Assert.Single(handler.Requests).Fields;
        Assert.False(fields.ContainsKey("url"));
        Assert.False(fields.ContainsKey("url_title"));
    }

    [Fact]
    public async Task Nothing_is_sent_when_pushover_is_not_configured()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK);
        await Client(handler, new PushoverOptions())
            .SendAsync(new PushMessage { Title = "t", Message = "m" });

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task A_refused_push_throws_without_a_retry()
    {
        var handler = new RecordingHandler(HttpStatusCode.BadRequest);
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Client(handler, Configured).SendAsync(new PushMessage { Title = "t", Message = "m" }));

        Assert.Single(handler.Requests);
    }

    [Fact]
    public void An_outage_alert_is_high_priority()
    {
        var push = OutageAlert.Build("Hub API", "Hub API - unreachable", "2026-10-22 10:00:00Z",
            "Auto-detected: probe could not reach service.");

        Assert.Equal("Outage: Hub API - unreachable", push.Title);
        Assert.Equal(PushPriority.High, push.Priority);
        Assert.StartsWith("New outage on Hub API: Hub API - unreachable", push.Message);
        Assert.Contains("Started: 2026-10-22 10:00:00Z", push.Message);
    }

    [Fact]
    public void A_recovery_says_the_service_is_back()
    {
        var push = OutageRecovered.Build("CMDS v5 API", "CMDS v5 API - unreachable",
            "2026-10-22 10:00:00Z", "2026-10-22 10:41:00Z", "41 min", "Resolved automatically.");

        Assert.Equal("Recovered: CMDS v5 API - unreachable", push.Title);
        Assert.Equal(PushPriority.Normal, push.Priority);
        Assert.StartsWith("CMDS v5 API is responding again", push.Message);
        Assert.Contains("Down for: 41 min", push.Message);
        Assert.Contains("Resolved automatically.", push.Message);
    }

    [Fact]
    public void A_problem_digest_links_to_the_latest_report()
    {
        var entry = new ProblemDigest.DigestEntry("fp1", "NullReferenceException",
            "Object reference not set", "hub-api", "Hub API", "live", "Live", 3,
            new DateTimeOffset(2026, 12, 10, 14, 32, 0, TimeSpan.Zero), 42);

        var push = ProblemDigest.Build(entry, "https://bump.example/");

        Assert.Equal("NullReferenceException in hub-api (live)", push.Title);
        Assert.Equal("https://bump.example/problems/42", push.Url);
        Assert.Contains("Occurrences: 3", push.Message);
        Assert.Contains("Fingerprint: fp1", push.Message);
        Assert.Null(ProblemDigest.Build(entry, "").Url);
    }

    private static PushoverClient Client(RecordingHandler handler, PushoverOptions options) =>
        new(new HttpClient(handler), options, NullLogger<PushoverClient>.Instance);

    private sealed record Recorded(string Uri, Dictionary<string, string> Fields);

    private sealed class RecordingHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public List<Recorded> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            var body = await request.Content!.ReadAsStringAsync(ct);
            var fields = body.Split('&')
                .Select(pair => pair.Split('=', 2))
                .ToDictionary(
                    kv => WebUtility.UrlDecode(kv[0]),
                    kv => WebUtility.UrlDecode(kv[1]));
            Requests.Add(new Recorded(request.RequestUri!.ToString(), fields));
            return new HttpResponseMessage(status) { Content = new StringContent("{\"status\":1}") };
        }
    }
}
