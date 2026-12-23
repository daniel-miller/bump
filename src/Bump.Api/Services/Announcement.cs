using Dapper;
using Npgsql;

namespace Bump.Api.Services;

public sealed class Announcement
{
    public int AnnouncementId { get; set; }
    public int? OwnerId { get; set; }
    public string AnnouncementTitle { get; set; } = "";
    public string AnnouncementType { get; set; } = "info";
    public string AnnouncementContent { get; set; } = "";
    public DateTimeOffset PublishAt { get; set; }
    public DateTimeOffset? AutoHideAt { get; set; }
    public bool NotifySubscribers { get; set; }
    public DateTimeOffset? DispatchedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}

public sealed class AnnouncementRepository(NpgsqlDataSource dataSource)
{
    private const string Cols = """
        SELECT announcement_key                    AS AnnouncementId,
               owner_key                           AS OwnerId,
               announcement_title                  AS AnnouncementTitle,
               announcement_type                   AS AnnouncementType,
               announcement_content                AS AnnouncementContent,
               announcement_publish_at             AS PublishAt,
               announcement_auto_hide_at           AS AutoHideAt,
               announcement_can_notify_subscribers AS NotifySubscribers,
               announcement_dispatched_at          AS DispatchedAt,
               announcement_created_by             AS CreatedBy,
               announcement_created_at             AS CreatedAt,
               announcement_updated_at             AS UpdatedAt
          FROM announcement
        """;

    public async Task<IReadOnlyList<Announcement>> ListAsync(int? ownerId, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        if (ownerId is int b)
        {
            var rows = await conn.QueryAsync<Announcement>(
                Cols + " WHERE owner_key = @B OR owner_key IS NULL ORDER BY announcement_publish_at DESC",
                new { B = b });
            return rows.AsList();
        }
        else
        {
            var rows = await conn.QueryAsync<Announcement>(Cols + " ORDER BY announcement_publish_at DESC");
            return rows.AsList();
        }
    }

    public async Task<IReadOnlyList<Announcement>> ListVisibleAsync(int? ownerId, DateTimeOffset now, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        if (ownerId is int b)
        {
            var rows = await conn.QueryAsync<Announcement>(
                Cols + " WHERE (owner_key = @B OR owner_key IS NULL)"
                     + " AND announcement_publish_at <= @Now"
                     + " AND (announcement_auto_hide_at IS NULL OR announcement_auto_hide_at > @Now)"
                     + " ORDER BY announcement_publish_at DESC",
                new { B = b, Now = now });
            return rows.AsList();
        }
        else
        {
            var rows = await conn.QueryAsync<Announcement>(
                Cols + " WHERE owner_key IS NULL"
                     + " AND announcement_publish_at <= @Now"
                     + " AND (announcement_auto_hide_at IS NULL OR announcement_auto_hide_at > @Now)"
                     + " ORDER BY announcement_publish_at DESC",
                new { Now = now });
            return rows.AsList();
        }
    }

    public async Task<Announcement?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<Announcement>(Cols + " WHERE announcement_key = @I", new { I = id });
    }

    public async Task<Announcement> CreateAsync(int? ownerId, string title, string type, string content, DateTimeOffset publishAt, DateTimeOffset? autoHideAt, bool notifySubscribers, string? createdBy, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleAsync<Announcement>(
            """
            INSERT INTO announcement (owner_key, announcement_title, announcement_type, announcement_content, announcement_publish_at, announcement_auto_hide_at, announcement_can_notify_subscribers, announcement_created_by)
            VALUES (@B, @T, @Y, @C, @P, @H, @N, @U)
            RETURNING announcement_key                    AS AnnouncementId,
                      owner_key                           AS OwnerId,
                      announcement_title                  AS AnnouncementTitle,
                      announcement_type                   AS AnnouncementType,
                      announcement_content                AS AnnouncementContent,
                      announcement_publish_at             AS PublishAt,
                      announcement_auto_hide_at           AS AutoHideAt,
                      announcement_can_notify_subscribers AS NotifySubscribers,
                      announcement_dispatched_at          AS DispatchedAt,
                      announcement_created_by             AS CreatedBy,
                      announcement_created_at             AS CreatedAt,
                      announcement_updated_at             AS UpdatedAt
            """,
            new { B = ownerId, T = title, Y = type, C = content, P = publishAt, H = autoHideAt, N = notifySubscribers, U = createdBy });
    }

    public async Task UpdateAsync(int id, string title, string type, string content, DateTimeOffset publishAt, DateTimeOffset? autoHideAt, bool notifySubscribers, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            """
            UPDATE announcement
               SET announcement_title = @T,
                   announcement_type = @Y,
                   announcement_content = @C,
                   announcement_publish_at = @P,
                   announcement_auto_hide_at = @H,
                   announcement_can_notify_subscribers = @N,
                   announcement_updated_at = now()
             WHERE announcement_key = @I
            """,
            new { I = id, T = title, Y = type, C = content, P = publishAt, H = autoHideAt, N = notifySubscribers });
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var rows = await conn.ExecuteAsync("DELETE FROM announcement WHERE announcement_key = @I", new { I = id });
        return rows > 0;
    }
}
