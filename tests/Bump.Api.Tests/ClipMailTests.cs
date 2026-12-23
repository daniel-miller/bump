using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bump.Api.Mail;
using Bump.Api.Mail.MailTemplates;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bump.Api.Tests;

// Bump hands every email to Clip, a mail broker, and holds no mail-service
// credential of its own.
public class ClipMailTests
{
    private static readonly ClipOptions Configured = new()
    {
        BaseUrl = "https://clip.example/api/",
        ApiKey = "clip_live_key",
        Domain = "mail.example.org",
        From = "Bump <bump@mail.example.org>",
    };

    [Fact]
    public async Task An_email_goes_to_Clip_as_a_sealed_dispatch_of_one()
    {
        var clip = new FakeClip("queued");
        await Client(clip).SendAsync(SubscriberConfirm.Build(
            "ana@example.org", "Acme", "https://bump.example/confirm?t=1", "https://bump.example/unsubscribe?t=1"));

        var request = Assert.Single(clip.Requests);
        Assert.Equal("https://clip.example/api/dispatches", request.Uri);
        Assert.Equal("Bearer clip_live_key", request.Authorization);

        var body = request.Body;
        Assert.True(Guid.TryParse((string?)body["dispatchId"], out _));
        Assert.Equal("SubscriberConfirm", (string?)body["label"]);
        Assert.Equal("SubscriberConfirm", (string?)body["tag"]);
        Assert.True((bool?)body["sealed"]);
        Assert.Equal("mail.example.org", (string?)body["sender"]!["domain"]);
        Assert.Equal("Bump", (string?)body["sender"]!["fromName"]);
        Assert.Equal("bump@mail.example.org", (string?)body["sender"]!["fromAddress"]);

        var recipient = Assert.Single(body["recipients"]!.AsArray())!;
        Assert.True(Guid.TryParse((string?)recipient["deliveryId"], out _));
        Assert.Equal("ana@example.org", (string?)recipient["to"]);
        Assert.Contains("https://bump.example/confirm?t=1", (string?)recipient["text"]);
        Assert.Null(recipient["html"]);
    }

    [Theory]
    [InlineData("queued")]
    [InlineData("delivered")]
    [InlineData("pending")]
    [InlineData("shredded")]
    public async Task An_email_Clip_took_counts_as_sent(string status)
    {
        await Client(new FakeClip(status)).SendAsync(AnnouncementPublished.Build("ana@example.org", "Acme", "t", "c", "u"));
    }

    [Theory]
    [InlineData("rejected")]
    [InlineData("failed")]
    [InlineData("cancelled")]
    public async Task An_email_Clip_did_not_send_throws(string status)
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Client(new FakeClip(status)).SendAsync(AnnouncementPublished.Build("ana@example.org", "Acme", "t", "c", "u")));

        Assert.Contains(status, ex.Message);
    }

    // Problem #408 in Bump said only "One or more validation errors occurred." The field Clip
    // names is what tells an operator what to fix.
    [Fact]
    public async Task A_refusal_names_the_field_Clip_refused()
    {
        var clip = new FakeClip(HttpStatusCode.BadRequest,
            """{"title":"One or more validation errors occurred.","status":400,"errors":{"sender.fromAddress":["The From address must be at mail.example.org."]}}""");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Client(clip).SendAsync(AnnouncementPublished.Build("ana@example.org", "Acme", "t", "c", "u")));

        Assert.Contains("sender.fromAddress: The From address must be at mail.example.org.", ex.Message);
        Assert.Single(clip.Requests);
    }

    [Fact]
    public async Task A_boards_subscribers_get_one_dispatch_each_with_their_own_link()
    {
        var clip = new FakeClip("queued");
        var messages = new[] { "ana", "ben", "cy" }
            .Select(name => OutageOpened.Build($"{name}@example.org", "Acme", "Acme API - unreachable",
                "Investigating", "2026-12-11 10:00:00Z", $"https://bump.example/unsubscribe?token={name}"))
            .ToList();

        await Client(clip).SendAllAsync(messages);

        var body = Assert.Single(clip.Requests).Body;
        Assert.Equal("[Acme] Outage: Acme API - unreachable", (string?)body["label"]);
        Assert.Equal("OutageOpened", (string?)body["tag"]);

        var recipients = body["recipients"]!.AsArray();
        Assert.Equal(["ana@example.org", "ben@example.org", "cy@example.org"],
            recipients.Select(r => (string?)r!["to"]));
        Assert.Contains("unsubscribe?token=ben", (string?)recipients[1]!["text"]);
        Assert.DoesNotContain("token=ana", (string?)recipients[1]!["text"]);
        Assert.Equal(3, recipients.Select(r => (string?)r!["deliveryId"]).Distinct().Count());
    }

    // The other subscribers' email went, so one failed delivery is logged rather than thrown.
    [Fact]
    public async Task A_failed_delivery_in_a_boards_dispatch_does_not_throw()
    {
        var clip = new FakeClip("queued", "failed");
        var messages = new[] { "ana", "ben" }
            .Select(name => AnnouncementPublished.Build($"{name}@example.org", "Acme", "Maintenance",
                "Sunday 02:00", "https://bump.example/unsubscribe?token=t"))
            .ToList();

        await Client(clip).SendAllAsync(messages);

        Assert.Single(clip.Requests);
    }

    [Fact]
    public async Task A_dispatch_carries_one_kind_of_email()
    {
        var clip = new FakeClip("queued");
        var mixed = new[]
        {
            AnnouncementPublished.Build("ana@example.org", "Acme", "t", "c", "u"),
            SubscriberAdded.Build("ben@example.org", "Acme", "https://bump.example/boards/acme", "u"),
        };

        await Assert.ThrowsAsync<ArgumentException>(() => Client(clip).SendAllAsync(mixed));
        Assert.Empty(clip.Requests);
    }

    [Fact]
    public async Task No_subscribers_means_no_dispatch()
    {
        var clip = new FakeClip("queued");
        await Client(clip).SendAllAsync([]);

        Assert.Empty(clip.Requests);
    }

    [Fact]
    public async Task Nothing_is_sent_when_Clip_is_not_configured()
    {
        var clip = new FakeClip("queued");
        var client = Client(clip, new ClipOptions());

        await client.SendAsync(AnnouncementPublished.Build("ana@example.org", "Acme", "t", "c", "u"));
        await client.SendAllAsync([AnnouncementPublished.Build("ana@example.org", "Acme", "t", "c", "u")]);

        Assert.Empty(clip.Requests);
    }

    // Clip answers a repeat of the same dispatch with the one it already holds, so a retry
    // after a server error cannot send an email twice.
    [Fact]
    public async Task A_server_error_is_retried_as_the_same_dispatch()
    {
        var clip = new FakeClip("queued") { FailFirst = HttpStatusCode.ServiceUnavailable };
        await Client(clip).SendAsync(AnnouncementPublished.Build("ana@example.org", "Acme", "t", "c", "u"));

        Assert.Equal(2, clip.Requests.Count);
        Assert.Equal((string?)clip.Requests[0].Body["dispatchId"], (string?)clip.Requests[1].Body["dispatchId"]);
        Assert.Equal(
            (string?)clip.Requests[0].Body["recipients"]![0]!["deliveryId"],
            (string?)clip.Requests[1].Body["recipients"]![0]!["deliveryId"]);
    }

    [Fact]
    public async Task A_long_label_is_shortened_to_Clips_limit()
    {
        var clip = new FakeClip("queued");
        var title = new string('x', 300);
        await Client(clip).SendAllAsync(
            [OutageResolved.Build("ana@example.org", "Acme", title, "s", "r", "1 min", "u")]);

        var label = (string?)Assert.Single(clip.Requests).Body["label"];
        Assert.Equal(ClipMailClient.MaxLabel, label!.Length);
        Assert.EndsWith("...", label);
    }

    [Fact]
    public void Settings_without_a_Clip_address_switch_email_off_without_complaint()
    {
        Assert.False(new ClipOptions().IsConfigured);
        Assert.Empty(new ClipOptions().Problems());
        Assert.Empty(Configured.Problems());
    }

    [Fact]
    public void Half_set_Clip_settings_are_refused()
    {
        var problems = new ClipOptions { BaseUrl = "https://clip.example/api" }.Problems();

        Assert.Contains(problems, p => p.Contains("ApiKey"));
        Assert.Contains(problems, p => p.Contains("Domain"));
        Assert.Contains(problems, p => p.Contains("From"));
    }

    [Theory]
    [InlineData("http://clip.example/api", "bump@mail.example.org", "https")]
    [InlineData("https://clip.example/api", "bump@example.com", "at mail.example.org")]
    public void Clip_settings_that_would_fail_every_email_are_refused(string baseUrl, string from, string expected)
    {
        var problems = new ClipOptions
        {
            BaseUrl = baseUrl, ApiKey = "k", Domain = "mail.example.org", From = from,
        }.Problems();

        Assert.Contains(problems, p => p.Contains(expected));
    }

    [Fact]
    public void A_local_Clip_over_plain_http_is_allowed()
    {
        var options = new ClipOptions
        {
            BaseUrl = "http://localhost:5155/api", ApiKey = "k", Domain = "mail.example.org",
            From = "bump@mail.example.org",
        };

        Assert.Empty(options.Problems());
    }

    private static ClipMailClient Client(FakeClip clip, ClipOptions? options = null) =>
        new(new HttpClient(clip), options ?? Configured, NullLogger<ClipMailClient>.Instance);

    private sealed record Recorded(string Uri, string? Authorization, JsonNode Body);

    // Answers each dispatch the way Clip does for a small sealed one: a result per recipient,
    // under the delivery id the request gave it. Statuses are handed out in recipient order.
    private sealed class FakeClip : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string? _answer;
        private readonly string[] _statuses = [];

        public FakeClip(params string[] statuses)
        {
            _status = HttpStatusCode.Created;
            _statuses = statuses;
        }

        public FakeClip(HttpStatusCode status, string answer)
        {
            _status = status;
            _answer = answer;
        }

        public HttpStatusCode? FailFirst { get; init; }

        public List<Recorded> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!;
            Requests.Add(new Recorded(request.RequestUri!.ToString(),
                request.Headers.Authorization?.ToString(), body));

            if (FailFirst is { } fail && Requests.Count == 1)
                return new HttpResponseMessage(fail) { Content = new StringContent("{}") };

            if (_answer is not null)
                return new HttpResponseMessage(_status) { Content = new StringContent(_answer) };

            var results = body["recipients"]!.AsArray().Select((r, i) => new
            {
                deliveryId = (string?)r!["deliveryId"],
                status = _statuses[Math.Min(i, _statuses.Length - 1)],
            });
            var answer = JsonSerializer.Serialize(new { dispatchId = (string?)body["dispatchId"], results });
            return new HttpResponseMessage(_status)
            {
                Content = new StringContent(answer, Encoding.UTF8, "application/json"),
            };
        }
    }
}
