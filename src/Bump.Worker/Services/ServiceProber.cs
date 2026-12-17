using System.Diagnostics;
using Bump.Api;
using Bump.Api.Mail;
using Bump.Api.Mail.MailTemplates;
using Bump.Api.Push;
using Bump.Api.Services;
using Newtonsoft.Json;

namespace Bump.Worker.Services;

/// <summary>
/// Polls every active service on a fixed interval (default 60s), classifies
/// the response, mutates service_state and service_daily, opens an outage
/// once failures are confirmed, and resolves an outage it opened once
/// recovery is confirmed.
/// </summary>
public sealed class ServiceProber : BackgroundService
{
    private readonly ILogger<ServiceProber> _logger;
    private readonly ServiceRepository _services;
    private readonly OutageRepository _outages;
    private readonly OwnerRepository _owners;
    private readonly SubscriberRepository _subscribers;
    private readonly IMailClient _mail;
    private readonly IPushClient _push;
    private readonly IHttpClientFactory _httpFactory;
    private readonly WorkerStatus _status;
    private readonly TimeSpan _interval;
    private readonly TimeSpan _timeout;
    private readonly int _degradedLatencyMs;
    private readonly int _failureThreshold;
    private readonly int _historyBars;
    private readonly string _publicBaseUrl;
    private readonly IReadOnlyList<MaintenanceWindow> _maintenanceWindows;

    public ServiceProber(
        ILogger<ServiceProber> logger,
        IConfiguration config,
        ServicesSettings settings,
        ServiceRepository services,
        OutageRepository outages,
        OwnerRepository owners,
        SubscriberRepository subscribers,
        IMailClient mail,
        IPushClient push,
        IHttpClientFactory httpFactory,
        WorkerStatus status)
    {
        _logger = logger;
        _services = services;
        _outages = outages;
        _owners = owners;
        _subscribers = subscribers;
        _mail = mail;
        _push = push;
        _httpFactory = httpFactory;
        _status = status;
        _interval = settings.Interval;
        _timeout = settings.Timeout;
        _degradedLatencyMs = settings.DegradedLatencyMs;
        _failureThreshold = settings.FailureThreshold;
        _historyBars = settings.HistoryBars;
        _publicBaseUrl = (config["Bump:Web:BaseUrl"] ?? "").TrimEnd('/');
        _maintenanceWindows = settings.MaintenanceWindows;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Service prober started. Interval {Interval}.", _interval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (IsInMaintenanceWindow(DateTimeOffset.UtcNow, out var window))
                {
                    _logger.LogInformation(
                        "Service prober paused for maintenance window {Start} - {End}.",
                        window.Start, window.End);
                }
                else
                {
                    await TickAsync(stoppingToken);
                    _status.RecordServiceTick();
                    _status.ClearError();
                }
            }
            catch (Exception ex)
            {
                _status.RecordError(ex);
                _logger.LogError(ex, "Service tick failed.");
            }
            await Task.Delay(_interval, stoppingToken);
        }
    }

    private async Task TickAsync(CancellationToken ct)
    {
        var services = await _services.ListActiveAsync(ct);
        if (services.Count == 0) return;

        var http = _httpFactory.CreateClient("probe");

        var tasks = services.Select(m => ProbeOneAsync(m, http, ct)).ToList();
        await Task.WhenAll(tasks);

        await _services.PruneOldDailyAsync(ct);
        await _services.PruneOldProbeEventsAsync(ct);
    }

    private async Task ProbeOneAsync(Service service, HttpClient http, CancellationToken ct)
    {
        int? statusCode = null;
        long latencyMs = 0;
        bool networkError = false;

        var sw = Stopwatch.StartNew();
        try
        {
            if (!ProbeAddressGuard.TryValidateUrl(service.ServiceUrl, out _, out var urlErr))
            {
                _logger.LogWarning("Skipping service {Handle}: {Reason}", service.ServiceHandle, urlErr);
                networkError = true;
            }
            else
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, service.ServiceUrl);
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                // Same budget as the HttpClient timeout. This used to be a literal 5s that
                // silently disagreed with Bump:Services:TimeoutSeconds once that was raised.
                cts.CancelAfter(_timeout);
                using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                statusCode = (int)resp.StatusCode;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            networkError = true;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Probe error for {Handle}.", service.ServiceHandle);
            networkError = true;
        }
        sw.Stop();
        latencyMs = sw.ElapsedMilliseconds;

        var status = ServiceClassifier.Classify(statusCode, latencyMs, networkError, _degradedLatencyMs);

        // Update state.
        var state = await _services.GetStateAsync(service.ServiceId, ct);
        var history = state?.History ?? Enumerable.Repeat(ServiceStatuses.Operational, _historyBars).ToList();
        history.Add(status);
        if (history.Count > _historyBars) history = history.Skip(history.Count - _historyBars).ToList();

        // Debounce: one failed probe does not open an outage. A transient blip
        // (a single CDN 5xx or a one-off timeout, routine on GitHub Pages) would
        // otherwise open and close incidents several times a day. Only a run of
        // consecutive down probes reaching FailureThreshold counts. Any reachable
        // probe in between resets the run.
        // The same threshold confirms recovery: a run of reachable probes resolves an
        // outage the prober opened. The open outage matters both ways, since it stops
        // a second one opening while the service stays down and it is what a recovery
        // closes, so a healthy service looks it up every tick (one keyed read).
        DateTimeOffset? lastOutageAt = state?.LastOutageAt;
        bool lookForOutage = OutagePolicy.OutageConfirmed(history, _failureThreshold)
            || OutagePolicy.RecoveryConfirmed(history, _failureThreshold);
        Outage? openOutage = lookForOutage ? await _outages.GetOpenForServiceAsync(service.ServiceId, ct) : null;
        var action = OutagePolicy.Decide(history, _failureThreshold, openOutage is not null, openOutage?.AutoCreated == true);
        bool freshOutage = action == OutageAction.Open;
        if (freshOutage) lastOutageAt = DateTimeOffset.UtcNow;

        await _services.UpsertStateAsync(
            service.ServiceId,
            JsonConvert.SerializeObject(history),
            (int)latencyMs,
            status,
            DateTimeOffset.UtcNow,
            lastOutageAt,
            ct);

        // Dual-write during the service_daily → probe_event transition. Both
        // tables receive every tick; reads have already cut over to probe_event.
        // service_daily writes will be removed once the historical data window
        // is filled (≥7 days post-deploy).
        bool isOperational = status == ServiceStatuses.Operational;
        await _services.IncrementDailyAsync(
            service.ServiceId,
            DateOnly.FromDateTime(DateTime.UtcNow),
            isOperational,
            latencyMs,
            ct);
        await _services.InsertProbeEventAsync(
            service.ServiceId,
            isOperational,
            (int)latencyMs,
            status,
            ct);

        // Auto-outage on fresh down or non-200 HTTP response.
        if (freshOutage)
        {
            var title = statusCode is int code
                ? $"{service.ServiceName} - HTTP {code}"
                : $"{service.ServiceName} - unreachable";
            var detail = statusCode is int code2
                ? $"Auto-detected: probe returned HTTP {code2}."
                : "Auto-detected: probe could not reach service.";
            var outage = await _outages.CreateAsync(service.ServiceId, title, region: null, rootCause: null, autoCreated: true, createdBy: null, ct);
            await _outages.AppendUpdateAsync(outage.OutageId, OutageStatuses.Investigating, detail, published: true, createdBy: null, ct);

            await _push.SendAsync(OutageAlert.Build(service.ServiceName, title, outage.StartedAt.ToString("u"), detail), ct);

            await NotifySubscribersAsync(service.ServiceId, (email, board, unsubUrl) =>
                OutageOpened.Build(email, board, title, OutageStatuses.Investigating, outage.StartedAt.ToString("u"), unsubUrl), ct);
        }
        else if (action == OutageAction.Resolve)
        {
            await ResolveAsync(service, openOutage!, ct);
        }
    }

    // Closes an outage the prober opened, and tells the same people the opening was
    // sent to. Before this, an auto-detected outage stayed open until an admin closed
    // it, nobody heard that the service was back, and while it stayed open the same
    // service could not raise a new one.
    private async Task ResolveAsync(Service service, Outage outage, CancellationToken ct)
    {
        var resolvedAt = DateTimeOffset.UtcNow;
        var detail = $"Resolved automatically: the service answered {Math.Max(1, _failureThreshold)} probes in a row.";
        await _outages.AppendUpdateAsync(outage.OutageId, OutageStatuses.Resolved, detail, published: true, createdBy: null, ct);

        var startedAt = outage.StartedAt.ToString("u");
        var resolved = resolvedAt.ToString("u");
        var downFor = OutageDuration.Describe(resolvedAt - outage.StartedAt);
        _logger.LogInformation("Resolved outage {OutageId} on {Handle} after {DownFor}.",
            outage.OutageId, service.ServiceHandle, downFor);

        await _push.SendAsync(OutageRecovered.Build(service.ServiceName, outage.OutageTitle, startedAt, resolved, downFor, detail), ct);

        await NotifySubscribersAsync(service.ServiceId, (email, board, unsubUrl) =>
            OutageResolved.Build(email, board, outage.OutageTitle, startedAt, resolved, downFor, unsubUrl), ct);
    }

    // Emails the confirmed subscribers of every board that carries the service, as one dispatch
    // per board. build receives the address, the board name, and that subscriber's unsubscribe
    // link. A board whose dispatch Clip refuses is logged, and the other boards still hear.
    private async Task NotifySubscribersAsync(
        int serviceId, Func<string, string, string, MailMessage> build, CancellationToken ct)
    {
        var ownerIds = await _owners.GetOwnerIdsForServiceAsync(serviceId, ct);
        foreach (var ownerId in ownerIds)
        {
            var owner = await _owners.GetByIdAsync(ownerId, ct);
            if (owner is null) continue;
            var subs = await _subscribers.ListConfirmedAsync(ownerId, ct);
            var messages = subs
                .Select(s => build(s.SubscriberEmail, owner.OwnerName,
                    $"{_publicBaseUrl}/unsubscribe?token={SubscriberRepository.EncodeToken(s.UnsubscribeToken)}"))
                .ToList();
            try
            {
                await _mail.SendAllAsync(messages, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "The subscribers of {Owner} did not hear of service {ServiceId}.",
                    owner.OwnerName, serviceId);
            }
        }
    }

    // TimeZoneInfo.FindSystemTimeZoneById accepts IANA ids on both
    // Windows and Linux since .NET 8 (built-in TZ converter).
    private static readonly TimeZoneInfo DefaultMaintenanceZone =
        TimeZoneInfo.FindSystemTimeZoneById("America/Denver");

    private bool IsInMaintenanceWindow(DateTimeOffset nowUtc, out MaintenanceWindow window)
    {
        foreach (var w in _maintenanceWindows)
        {
            if (!TimeOnly.TryParse(w.Start, out var start)) continue;
            if (!TimeOnly.TryParse(w.End, out var end)) continue;
            var zone = ResolveZone(w.TimeZone);
            var localNow = TimeOnly.FromDateTime(
                TimeZoneInfo.ConvertTime(nowUtc, zone).DateTime);
            bool inside = start <= end
                ? localNow >= start && localNow < end
                : localNow >= start || localNow < end; // wraps past midnight
            if (inside)
            {
                window = w;
                return true;
            }
        }
        window = default!;
        return false;
    }

    private TimeZoneInfo ResolveZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return DefaultMaintenanceZone;
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            _logger.LogWarning(
                "Unknown maintenance window time zone '{Id}', falling back to {Default}.",
                id, DefaultMaintenanceZone.Id);
            return DefaultMaintenanceZone;
        }
    }
}

