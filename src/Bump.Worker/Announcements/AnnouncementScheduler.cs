using Bump.Api;
using Bump.Api.Mail;
using Bump.Api.Mail.MailTemplates;
using Bump.Api.Services;
using Dapper;
using Npgsql;

namespace Bump.Worker.Announcements;

/// <summary>
/// Ticks every minute. Picks up announcements whose publish_at is past and
/// dispatched_at is null, claims them with SELECT ... FOR UPDATE SKIP
/// LOCKED, marks dispatched, and (when notify_subscribers is true) emails
/// confirmed subscribers of the matching owner.
/// </summary>
public sealed class AnnouncementScheduler : BackgroundService
{
    private readonly ILogger<AnnouncementScheduler> _logger;
    private readonly NpgsqlDataSource _dataSource;
    private readonly OwnerRepository _owners;
    private readonly SubscriberRepository _subscribers;
    private readonly IMailClient _mail;
    private readonly TimeSpan _interval;
    private readonly string _publicBaseUrl;
    private readonly WorkerStatus _status;

    public AnnouncementScheduler(
        ILogger<AnnouncementScheduler> logger,
        IConfiguration config,
        AnnouncementsSettings announcements,
        NpgsqlDataSource dataSource,
        OwnerRepository owners,
        SubscriberRepository subscribers,
        IMailClient mail,
        WorkerStatus status)
    {
        _logger = logger;
        _dataSource = dataSource;
        _owners = owners;
        _subscribers = subscribers;
        _mail = mail;
        _status = status;
        _interval = announcements.TickInterval;
        _publicBaseUrl = (config["Bump:Web:BaseUrl"] ?? "").TrimEnd('/');
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Announcement scheduler started. Interval {Interval}.", _interval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await TickAsync(stoppingToken);
                _status.RecordAnnouncementTick();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Announcement tick failed.");
            }
            await Task.Delay(_interval, stoppingToken);
        }
    }

    private async Task TickAsync(CancellationToken ct)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var due = await conn.QueryAsync<Announcement>(
            """
            SELECT announcement_key                    AS AnnouncementId,
                   owner_key                           AS OwnerId,
                   announcement_title                  AS AnnouncementTitle,
                   announcement_type                   AS AnnouncementType,
                   announcement_content                AS AnnouncementContent,
                   announcement_publish_at             AS PublishAt,
                   announcement_auto_hide_at           AS AutoHideAt,
                   announcement_can_notify_subscribers AS NotifySubscribers,
                   announcement_dispatched_at          AS DispatchedAt,
                   creator_account_id                  AS CreatedBy,
                   announcement_created_at             AS CreatedAt,
                   announcement_updated_at             AS UpdatedAt
              FROM announcement
             WHERE announcement_publish_at <= now()
               AND announcement_dispatched_at IS NULL
             FOR UPDATE SKIP LOCKED
            """,
            transaction: tx);

        var list = due.ToList();
        if (list.Count == 0)
        {
            await tx.CommitAsync(ct);
            return;
        }

        foreach (var a in list)
        {
            await conn.ExecuteAsync(
                "UPDATE announcement SET announcement_dispatched_at = now() WHERE announcement_key = @I",
                new { I = a.AnnouncementId }, tx);
        }

        await tx.CommitAsync(ct);

        // Send emails outside the transaction. Each board's subscribers get the announcement as
        // one dispatch, each with their own unsubscribe link. A board whose dispatch Clip refuses
        // is logged, and the other boards still hear of the announcement.
        foreach (var a in list)
        {
            if (!a.NotifySubscribers) continue;
            var ownerIds = a.OwnerId is int oid ? new[] { oid } : (await _owners.ListAsync(ct)).Select(o => o.OwnerId).ToArray();
            foreach (var ownerId in ownerIds)
            {
                var owner = await _owners.GetByIdAsync(ownerId, ct);
                if (owner is null) continue;
                var subs = await _subscribers.ListConfirmedAsync(ownerId, ct);
                var messages = subs
                    .Select(s => AnnouncementPublished.Build(s.SubscriberEmail, owner.OwnerName,
                        a.AnnouncementTitle, a.AnnouncementContent,
                        $"{_publicBaseUrl}/unsubscribe?token={SubscriberRepository.EncodeToken(s.UnsubscribeToken)}"))
                    .ToList();
                try
                {
                    await _mail.SendAllAsync(messages, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Announcement {AnnouncementId} did not reach the subscribers of {Owner}.",
                        a.AnnouncementId, owner.OwnerName);
                }
            }
        }
    }
}
