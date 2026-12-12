using System.Text.RegularExpressions;
using Dapper;
using Newtonsoft.Json;
using Npgsql;

namespace Bump.Api.Services;

public sealed class Service
{
    public int ServiceId { get; set; }
    public string ServiceHandle { get; set; } = "";
    public string ServiceName { get; set; } = "";
    public string ServiceUrl { get; set; } = "";
    public string ServiceOwner { get; set; } = "";
    public string ServiceEnvironment { get; set; } = "";
    public string ServiceApp { get; set; } = "";
    public bool ServicePaused { get; set; }
    public int? SiteId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}

public sealed class ServiceState
{
    public int ServiceId { get; set; }
    public string HistoryJson { get; set; } = "[]";
    public int LatencyMs { get; set; }
    public string LastStatus { get; set; } = ServiceStatuses.Operational;
    public DateTimeOffset? LastCheckAt { get; set; }
    public DateTimeOffset? LastOutageAt { get; set; }

    public List<string> History
    {
        get => JsonConvert.DeserializeObject<List<string>>(HistoryJson) ?? new List<string>();
        set => HistoryJson = JsonConvert.SerializeObject(value);
    }
}

public static class ServiceHandleRules
{
    private static readonly Regex HandlePattern = new(@"^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.Compiled);
    // Owner/environment handles: allow both '-' and '_' as separators.
    private static readonly Regex TagHandlePattern = new(@"^[a-z0-9]+([-_][a-z0-9]+)*$", RegexOptions.Compiled);

    public static IResult? ValidateHandle(string? handle)
    {
        if (string.IsNullOrWhiteSpace(handle))
            return JsonResults.UnprocessableEntity("Invalid handle", "Handle is required.");
        if (handle.Length > 60)
            return JsonResults.UnprocessableEntity("Invalid handle", "Handle must be 60 characters or fewer.");
        if (!HandlePattern.IsMatch(handle))
            return JsonResults.UnprocessableEntity("Invalid handle", "Handle must contain only lowercase letters, digits, and single hyphens.");
        return null;
    }

    public static IResult? ValidateTagHandle(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
            return JsonResults.UnprocessableEntity($"Invalid {fieldName}", $"{fieldName} is required.");
        if (value.Length > 60)
            return JsonResults.UnprocessableEntity($"Invalid {fieldName}", $"{fieldName} must be 60 characters or fewer.");
        if (!TagHandlePattern.IsMatch(value))
            return JsonResults.UnprocessableEntity($"Invalid {fieldName}", $"{fieldName} must contain only lowercase letters, digits, hyphens, and underscores.");
        return null;
    }
}

public sealed class ServiceRepository(NpgsqlDataSource dataSource)
{
    private const string Cols = """
        SELECT s.service_key             AS ServiceId,
               s.service_handle          AS ServiceHandle,
               s.service_name            AS ServiceName,
               s.service_url             AS ServiceUrl,
               o.owner_handle            AS ServiceOwner,
               e.environment_handle      AS ServiceEnvironment,
               a.app_handle              AS ServiceApp,
               s.service_is_paused       AS ServicePaused,
               s.service_iis_site_number AS SiteId,
               s.service_created_at      AS CreatedAt,
               s.service_updated_at      AS UpdatedAt
          FROM service s
          JOIN owner       o ON o.owner_key       = s.owner_key
          JOIN environment e ON e.environment_key = s.environment_key
          JOIN app         a ON a.app_key         = s.app_key
        """;

    // Roster order, not alphabetical: owners in infra roster position, then
    // environments by roster number, then service name.
    public async Task<IReadOnlyList<Service>> ListAsync(CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Service>(
            Cols + " ORDER BY o.owner_number NULLS LAST, o.owner_name, e.environment_number NULLS LAST, s.service_name");
        return rows.AsList();
    }

    public async Task<Service?> GetByHandleAsync(string handle, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<Service>(Cols + " WHERE s.service_handle = @S", new { S = handle });
    }

    public async Task<Service?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<Service>(Cols + " WHERE s.service_key = @I", new { I = id });
    }

    public async Task<IReadOnlyList<Service>> ListActiveAsync(CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Service>(Cols + " WHERE s.service_is_paused = false");
        return rows.AsList();
    }

    // Every service belongs to an app (070). The caller has already checked
    // the app handle exists; it is the current handle, never an alias.
    public async Task<Service> CreateAsync(string handle, string name, string url, string owner, string environment, string app, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        var service = await conn.QuerySingleAsync<Service>(
            """
            WITH ins AS (
                INSERT INTO service (service_handle, service_name, service_url, owner_key, environment_key, app_key)
                VALUES (
                    @Handle, @Name, @Url,
                    (SELECT owner_key       FROM owner       WHERE owner_handle       = @Owner),
                    (SELECT environment_key FROM environment
                      WHERE environment_handle = @Environment
                         OR @Environment = ANY(environment_aliases)
                      LIMIT 1),
                    (SELECT app_key         FROM app         WHERE app_handle         = @App)
                )
                RETURNING service_key, service_handle, service_name, service_url,
                          owner_key, environment_key, app_key, service_is_paused, service_iis_site_number, service_created_at, service_updated_at
            )
            SELECT i.service_key             AS ServiceId,
                   i.service_handle          AS ServiceHandle,
                   i.service_name            AS ServiceName,
                   i.service_url             AS ServiceUrl,
                   o.owner_handle            AS ServiceOwner,
                   e.environment_handle      AS ServiceEnvironment,
                   a.app_handle              AS ServiceApp,
                   i.service_is_paused       AS ServicePaused,
                   i.service_iis_site_number AS SiteId,
                   i.service_created_at      AS CreatedAt,
                   i.service_updated_at      AS UpdatedAt
              FROM ins i
              JOIN owner       o ON o.owner_key       = i.owner_key
              JOIN environment e ON e.environment_key = i.environment_key
              JOIN app         a ON a.app_key         = i.app_key
            """,
            new { Handle = handle, Name = name, Url = url, Owner = owner, Environment = environment, App = app }, tx);

        // Pre-fill the history with operational so the UI bar isn't blank.
        var history = JsonConvert.SerializeObject(Enumerable.Repeat(ServiceStatuses.Operational, 60));
        await conn.ExecuteAsync(
            "INSERT INTO service_state (service_key, service_state_history_json) VALUES (@Id, @H::jsonb)",
            new { Id = service.ServiceId, H = history }, tx);

        await tx.CommitAsync(ct);
        return service;
    }

    // Renaming the handle is safe: every history table references service_key.
    public async Task UpdateAsync(string handle, string newHandle, string name, string url, string owner, string environment, string app, int? siteId, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            """
            UPDATE service
               SET service_handle  = @NewHandle,
                   service_name    = @Name,
                   service_url     = @Url,
                   owner_key       = (SELECT owner_key       FROM owner       WHERE owner_handle       = @Owner),
                   environment_key = (SELECT environment_key FROM environment
                                       WHERE environment_handle = @Environment
                                          OR @Environment = ANY(environment_aliases)
                                       LIMIT 1),
                   app_key         = (SELECT app_key         FROM app         WHERE app_handle         = @App),
                   service_iis_site_number = @SiteId,
                   service_updated_at = now()
             WHERE service_handle = @Handle
            """, new { Handle = handle, NewHandle = newHandle, Name = name, Url = url, Owner = owner, Environment = environment, App = app, SiteId = siteId });
    }

    public async Task SetPausedAsync(string handle, bool paused, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            "UPDATE service SET service_is_paused = @P, service_updated_at = now() WHERE service_handle = @S",
            new { S = handle, P = paused });
    }

    public async Task<bool> DeleteAsync(string handle, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var rows = await conn.ExecuteAsync("DELETE FROM service WHERE service_handle = @S", new { S = handle });
        return rows > 0;
    }

    // ------- State -------

    public async Task<ServiceState?> GetStateAsync(int serviceId, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<ServiceState>(
            """
            SELECT service_key                      AS ServiceId,
                   service_state_history_json::text AS HistoryJson,
                   service_state_latency_ms         AS LatencyMs,
                   service_state_last_status        AS LastStatus,
                   service_state_last_check_at      AS LastCheckAt,
                   service_state_last_outage_at     AS LastOutageAt
              FROM service_state
             WHERE service_key = @Id
            """, new { Id = serviceId });
    }

    public async Task<IReadOnlyDictionary<int, ServiceState>> GetStatesAsync(IEnumerable<int> ids, CancellationToken ct = default)
    {
        var list = ids.ToArray();
        if (list.Length == 0) return new Dictionary<int, ServiceState>();
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<ServiceState>(
            """
            SELECT service_key                      AS ServiceId,
                   service_state_history_json::text AS HistoryJson,
                   service_state_latency_ms         AS LatencyMs,
                   service_state_last_status        AS LastStatus,
                   service_state_last_check_at      AS LastCheckAt,
                   service_state_last_outage_at     AS LastOutageAt
              FROM service_state
             WHERE service_key = ANY(@Ids)
            """, new { Ids = list });
        return rows.ToDictionary(r => r.ServiceId);
    }

    public async Task UpsertStateAsync(int serviceId, string historyJson, int latencyMs, string lastStatus, DateTimeOffset lastCheckAt, DateTimeOffset? lastOutageAt, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            """
            INSERT INTO service_state (service_key, service_state_history_json, service_state_latency_ms, service_state_last_status, service_state_last_check_at, service_state_last_outage_at)
            VALUES (@Id, @H::jsonb, @L, @S, @C, @In)
            ON CONFLICT (service_key) DO UPDATE
               SET service_state_history_json   = EXCLUDED.service_state_history_json,
                   service_state_latency_ms     = EXCLUDED.service_state_latency_ms,
                   service_state_last_status    = EXCLUDED.service_state_last_status,
                   service_state_last_check_at  = EXCLUDED.service_state_last_check_at,
                   service_state_last_outage_at = COALESCE(EXCLUDED.service_state_last_outage_at, service_state.service_state_last_outage_at)
            """,
            new { Id = serviceId, H = historyJson, L = latencyMs, S = lastStatus, C = lastCheckAt, In = lastOutageAt });
    }

    // ------- Daily metrics -------

    public sealed class DailyRow
    {
        public int ServiceId { get; set; }
        public DateTime Day { get; set; }
        public int Probes { get; set; }
        // Strictly operational probes (excludes degraded). Kept for a future
        // performance metric; availability math uses UpCount instead.
        public int OperationalCount { get; set; }
        // Reachable probes = not down (operational + degraded). This is the
        // availability numerator: a slow-but-reachable endpoint counts as up.
        public int UpCount { get; set; }
        public long LatencySumMs { get; set; }
    }

    // DateOnly (not DateTime) so Npgsql binds straight to PG `date` without
    // going through `timestamptz`. A `DateTime` with `Kind=Utc` would be sent
    // as `timestamptz` and PG would cast it to `date` using the session
    // `timezone` GUC, shifting UTC-midnight probes into the previous local
    // day's row when the server is west of UTC.
    public async Task IncrementDailyAsync(int serviceId, DateOnly day, bool isOperational, long latencyMs, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            """
            INSERT INTO service_daily (service_key, service_daily_date, service_daily_probe_count, service_daily_operational_count, service_daily_latency_sum_ms)
            VALUES (@Id, @D, 1, @O, @L)
            ON CONFLICT (service_key, service_daily_date) DO UPDATE
               SET service_daily_probe_count            = service_daily.service_daily_probe_count + 1,
                   service_daily_operational_count = service_daily.service_daily_operational_count + EXCLUDED.service_daily_operational_count,
                   service_daily_latency_sum_ms    = service_daily.service_daily_latency_sum_ms + EXCLUDED.service_daily_latency_sum_ms
            """,
            new { Id = serviceId, D = day, O = isOperational ? 1 : 0, L = latencyMs });
    }

    public async Task PruneOldDailyAsync(CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync("DELETE FROM service_daily WHERE service_daily_date < (current_date - interval '30 days')");
    }

    // ------- Raw probe events (TZ-flexible aggregation) -------

    public async Task InsertProbeEventAsync(int serviceId, bool isOperational, int latencyMs, string probeStatus, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            """
            INSERT INTO probe_event (service_key, probe_event_is_operational, probe_event_latency_ms, probe_event_status)
            VALUES (@Id, @Op, @L, @S)
            """,
            new { Id = serviceId, Op = isOperational, L = latencyMs, S = probeStatus });
    }

    public async Task PruneOldProbeEventsAsync(CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync("DELETE FROM probe_event WHERE probe_event_checked_at < now() - interval '30 days'");
    }

    // DailyRow.Day reflects the calendar day in the requested IANA timezone.
    // Bucketing happens at read time via (checked_at AT TIME ZONE @Tz), so the
    // same raw probe rows can power charts in any account's display timezone.
    public async Task<IReadOnlyList<DailyRow>> GetDailyAsync(int serviceId, int days, string ianaTz, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<DailyRow>(
            """
            SELECT service_key                                                        AS ServiceId,
                   (date_trunc('day', probe_event_checked_at AT TIME ZONE @Tz))::date AS Day,
                   count(*)::int                                                      AS Probes,
                   count(*) FILTER (WHERE probe_event_is_operational)::int            AS OperationalCount,
                   count(*) FILTER (WHERE probe_event_status <> @Down)::int           AS UpCount,
                   coalesce(sum(probe_event_latency_ms), 0)::bigint                   AS LatencySumMs
              FROM probe_event
             WHERE service_key = @Id
               AND probe_event_checked_at >= (date_trunc('day', (now() AT TIME ZONE @Tz)) AT TIME ZONE @Tz)
                                 - make_interval(days => @Days)
             GROUP BY 1, 2
             ORDER BY 2
            """,
            new { Id = serviceId, Days = days, Tz = ianaTz, Down = ServiceStatuses.Down });
        return rows.AsList();
    }

    public async Task<IReadOnlyList<DailyRow>> GetDailyForServicesAsync(IEnumerable<int> serviceIds, int days, string ianaTz, CancellationToken ct = default)
    {
        var ids = serviceIds.ToArray();
        if (ids.Length == 0) return Array.Empty<DailyRow>();
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<DailyRow>(
            """
            SELECT service_key                                                        AS ServiceId,
                   (date_trunc('day', probe_event_checked_at AT TIME ZONE @Tz))::date AS Day,
                   count(*)::int                                                      AS Probes,
                   count(*) FILTER (WHERE probe_event_is_operational)::int            AS OperationalCount,
                   count(*) FILTER (WHERE probe_event_status <> @Down)::int           AS UpCount,
                   coalesce(sum(probe_event_latency_ms), 0)::bigint                   AS LatencySumMs
              FROM probe_event
             WHERE service_key = ANY(@Ids)
               AND probe_event_checked_at >= (date_trunc('day', (now() AT TIME ZONE @Tz)) AT TIME ZONE @Tz)
                                 - make_interval(days => @Days)
             GROUP BY 1, 2
             ORDER BY 2
            """,
            new { Ids = ids, Days = days, Tz = ianaTz, Down = ServiceStatuses.Down });
        return rows.AsList();
    }
}
