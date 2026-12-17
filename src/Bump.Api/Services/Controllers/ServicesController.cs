using Bump.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bump.Api.Services.Controllers;

[ApiController]
[Route("admin/services")]
[Tags("Services")]
[Authorize(AuthenticationSchemes = SessionAuthHandler.SchemeName, Roles = "admin")]
public sealed class ServicesController : ControllerBase
{
    private readonly ServiceRepository _services;
    private readonly AppRepository _apps;
    private readonly ITimezoneResolver _tz;

    public ServicesController(ServiceRepository services, AppRepository apps, ITimezoneResolver tz)
    {
        _services = services;
        _apps = apps;
        _tz = tz;
    }

    public sealed record ServiceDto(
        int ServiceId, string Handle, string Name, string Url, string Owner, string Environment, string App,
        bool Paused, int? SiteId,
        string LastStatus, int LatencyMs, decimal Uptime,
        IReadOnlyList<string> History, DateTimeOffset? LastCheckAt, DateTimeOffset? LastOutageAt,
        DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt);

    /// <summary>List every monitored service with its current status, uptime, and recent latency.</summary>
    [HttpGet(Name = "listServices")]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var services = await _services.ListAsync(ct);
        var ids = services.Select(m => m.ServiceId).ToList();
        var states = await _services.GetStatesAsync(ids, ct);
        var tz = await _tz.ResolveAsync(HttpContext.User, ct);
        var dailies = await _services.GetDailyForServicesAsync(ids, 14, tz, ct);
        var uptimeByService = dailies
            .GroupBy(d => d.ServiceId)
            .ToDictionary(g => g.Key, Availability);
        var dto = services.Select(m =>
        {
            states.TryGetValue(m.ServiceId, out var s);
            return new ServiceDto(
                m.ServiceId, m.ServiceHandle, m.ServiceName, m.ServiceUrl, m.ServiceOwner, m.ServiceEnvironment, m.ServiceApp,
                m.ServicePaused, m.SiteId,
                s?.LastStatus ?? ServiceStatuses.Operational, s?.LatencyMs ?? 0,
                uptimeByService.TryGetValue(m.ServiceId, out var up) ? up : 100m,
                s?.History ?? new List<string>(), s?.LastCheckAt, s?.LastOutageAt,
                m.CreatedAt, m.UpdatedAt);
        }).ToList();
        return Ok(dto);
    }

    // Availability over the window: reachable probes (operational + degraded,
    // i.e. not down) / total probes. The same definition the public board and
    // the trend bars use. No data in the window reads as 100%.
    private static decimal Availability(IEnumerable<ServiceRepository.DailyRow> rows)
    {
        int probes = rows.Sum(r => r.Probes);
        int up = rows.Sum(r => r.UpCount);
        return probes == 0 ? 100m : Math.Round((decimal)up / probes * 100m, 2);
    }

    public sealed record CreateServiceRequest(string Handle, string Name, string Url, string Owner, string Environment, string? App = null);

    /// <summary>Register a new service to monitor. The URL must resolve to a non-private address (RFC1918, link-local, and loopback are rejected).</summary>
    /// <remarks><c>App</c> is required and must be a current app handle: every service belongs to an app. Honors <c>Idempotency-Key</c>.</remarks>
    [HttpPost(Name = "createService")]
    [Idempotent]
    [RequestSizeLimit(4 * 1024)]
    public async Task<IActionResult> Create([FromBody] CreateServiceRequest req, CancellationToken ct)
    {
        var handleErr = ServiceHandleRules.ValidateHandle(req.Handle);
        if (handleErr is not null) return handleErr.AsAction();
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Length > 100)
        {
            return JsonResults.UnprocessableEntity("Invalid name", "Name is required and must be 100 characters or fewer.").AsAction();
        }
        if (!ProbeAddressGuard.TryValidateUrl(req.Url, out _, out var urlErr))
        {
            return JsonResults.UnprocessableEntity("Invalid URL", urlErr!).AsAction();
        }
        var ownerErr = ServiceHandleRules.ValidateTagHandle(req.Owner, "owner");
        if (ownerErr is not null) return ownerErr.AsAction();
        var envErr = ServiceHandleRules.ValidateTagHandle(req.Environment, "environment");
        if (envErr is not null) return envErr.AsAction();
        var appErr = await ValidateAppAsync(req.App);
        if (appErr is not null) return appErr.AsAction();

        try
        {
            var m = await _services.CreateAsync(req.Handle, req.Name, req.Url, req.Owner, req.Environment, req.App!, ct);
            return Created($"{Request.PathBase}/admin/services/{m.ServiceHandle}", new { handle = m.ServiceHandle });
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "23505")
        {
            return JsonResults.Conflict("Handle already exists").AsAction();
        }
    }

    /// <summary>Fetch a single service with its current state.</summary>
    [HttpGet("{handle}", Name = "getService")]
    public async Task<IActionResult> Get(string handle, CancellationToken ct)
    {
        var m = await _services.GetByHandleAsync(handle, ct);
        if (m is null) return NotFound();
        var s = await _services.GetStateAsync(m.ServiceId, ct);
        var tz = await _tz.ResolveAsync(HttpContext.User, ct);
        var dailies = await _services.GetDailyAsync(m.ServiceId, 14, tz, ct);
        return Ok(new ServiceDto(
            m.ServiceId, m.ServiceHandle, m.ServiceName, m.ServiceUrl, m.ServiceOwner, m.ServiceEnvironment, m.ServiceApp,
            m.ServicePaused, m.SiteId,
            s?.LastStatus ?? ServiceStatuses.Operational, s?.LatencyMs ?? 0, Availability(dailies),
            s?.History ?? new List<string>(), s?.LastCheckAt, s?.LastOutageAt,
            m.CreatedAt, m.UpdatedAt));
    }

    public sealed record UpdateServiceRequest(string? Name, string? Url, string? Owner, string? Environment, int? SiteId, string? App = null, string? Handle = null);

    /// <summary>Update service metadata, including its handle. Omitted fields are left unchanged.</summary>
    /// <remarks>Send <c>SiteId</c> as <c>0</c> to clear a previously recorded IIS site ID. A new <c>Handle</c> renames the service's URL; its history moves with it, since every record references the service by key.</remarks>
    [HttpPatch("{handle}", Name = "updateService")]
    [RequestSizeLimit(4 * 1024)]
    public async Task<IActionResult> Update(string handle, [FromBody] UpdateServiceRequest req, CancellationToken ct)
    {
        var m = await _services.GetByHandleAsync(handle, ct);
        if (m is null) return NotFound();

        var newHandle = req.Handle ?? m.ServiceHandle;
        var handleErr = ServiceHandleRules.ValidateHandle(newHandle);
        if (handleErr is not null) return handleErr.AsAction();

        var name = req.Name ?? m.ServiceName;
        var url = req.Url ?? m.ServiceUrl;
        var owner = req.Owner ?? m.ServiceOwner;
        var environment = req.Environment ?? m.ServiceEnvironment;
        var app = req.App ?? m.ServiceApp;
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100)
        {
            return JsonResults.UnprocessableEntity("Invalid name", "Name must be 1-100 characters.").AsAction();
        }
        if (!ProbeAddressGuard.TryValidateUrl(url, out _, out var urlErr))
        {
            return JsonResults.UnprocessableEntity("Invalid URL", urlErr!).AsAction();
        }
        var ownerErr = ServiceHandleRules.ValidateTagHandle(owner, "owner");
        if (ownerErr is not null) return ownerErr.AsAction();
        var envErr = ServiceHandleRules.ValidateTagHandle(environment, "environment");
        if (envErr is not null) return envErr.AsAction();
        if (req.App is not null)
        {
            var appErr = await ValidateAppAsync(req.App);
            if (appErr is not null) return appErr.AsAction();
        }

        // Site ID semantics: null = leave unchanged, 0 = clear, otherwise set.
        var siteId = req.SiteId is null ? m.SiteId : (req.SiteId == 0 ? null : req.SiteId);
        if (siteId is < 1 or > 999_999)
        {
            return JsonResults.UnprocessableEntity("Invalid site ID", "Site ID must be a five- or six-digit IIS site identifier.").AsAction();
        }

        try
        {
            await _services.UpdateAsync(handle, newHandle, name, url, owner, environment, app, siteId, ct);
            return NoContent();
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "23505")
        {
            return JsonResults.Conflict("Handle already exists", $"Another service already has the handle '{newHandle}'.").AsAction();
        }
    }

    // A service's app is written by its current handle: an alias is for
    // reporters still sending an old name, not for new configuration.
    private async Task<IResult?> ValidateAppAsync(string? app)
    {
        if (string.IsNullOrWhiteSpace(app))
            return JsonResults.UnprocessableEntity("Invalid app", "App is required. Every service belongs to an app.");
        if (await _apps.GetByHandleAsync(app) is null)
            return JsonResults.UnprocessableEntity("Unknown app", $"No app has the handle '{app}'.");
        return null;
    }

    /// <summary>Permanently delete a service.</summary>
    [HttpDelete("{handle}", Name = "deleteService")]
    public async Task<IActionResult> Delete(string handle, CancellationToken ct)
    {
        var ok = await _services.DeleteAsync(handle, ct);
        return ok ? NoContent() : NotFound();
    }

    /// <summary>Pause probes for this service. New probes will not run until resumed.</summary>
    /// <remarks>Honors <c>Idempotency-Key</c>.</remarks>
    [HttpPost("{handle}/pause", Name = "pauseService")]
    [Idempotent]
    public async Task<IActionResult> Pause(string handle, CancellationToken ct)
    {
        await _services.SetPausedAsync(handle, true, ct);
        return NoContent();
    }

    /// <summary>Resume probes for a previously paused service.</summary>
    /// <remarks>Honors <c>Idempotency-Key</c>.</remarks>
    [HttpPost("{handle}/resume", Name = "resumeService")]
    [Idempotent]
    public async Task<IActionResult> Resume(string handle, CancellationToken ct)
    {
        await _services.SetPausedAsync(handle, false, ct);
        return NoContent();
    }

    /// <summary>Daily uptime percentages for charting. <c>range</c> may be <c>24h</c>, <c>7d</c> (default), or <c>30d</c>.</summary>
    [HttpGet("{handle}/uptime", Name = "getServiceUptime")]
    public async Task<IActionResult> Uptime(string handle, [FromQuery] string range = "7d", CancellationToken ct = default)
    {
        var m = await _services.GetByHandleAsync(handle, ct);
        if (m is null) return NotFound();
        int days = ParseRange(range);
        var tz = await _tz.ResolveAsync(HttpContext.User, ct);
        var dailies = await _services.GetDailyAsync(m.ServiceId, days, tz, ct);
        var points = dailies.Select(d => new
        {
            day = d.Day.ToString("yyyy-MM-dd"),
            probes = d.Probes,
            uptime = d.Probes == 0 ? 100m : Math.Round((decimal)d.UpCount / d.Probes * 100m, 2)
        }).ToList();
        return Ok(new { range, points });
    }

    /// <summary>Daily average latency in milliseconds for charting. <c>range</c> may be <c>24h</c>, <c>7d</c> (default), or <c>30d</c>.</summary>
    [HttpGet("{handle}/latency", Name = "getServiceLatency")]
    public async Task<IActionResult> Latency(string handle, [FromQuery] string range = "7d", CancellationToken ct = default)
    {
        var m = await _services.GetByHandleAsync(handle, ct);
        if (m is null) return NotFound();
        int days = ParseRange(range);
        var tz = await _tz.ResolveAsync(HttpContext.User, ct);
        var dailies = await _services.GetDailyAsync(m.ServiceId, days, tz, ct);
        var points = dailies.Select(d => new
        {
            day = d.Day.ToString("yyyy-MM-dd"),
            probes = d.Probes,
            latencyMs = d.Probes == 0 ? 0 : (int)(d.LatencySumMs / d.Probes)
        }).ToList();
        return Ok(new { range, points });
    }

    private static int ParseRange(string range) => range switch { "24h" => 1, "30d" => 30, _ => 7 };
}
