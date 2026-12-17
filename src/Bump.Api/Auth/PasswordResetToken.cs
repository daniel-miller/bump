using Dapper;
using Npgsql;

namespace Bump.Api.Auth;

public sealed class PasswordResetToken
{
    public long TokenId { get; set; }
    public Guid UserId { get; set; }
    public byte[] TokenHash { get; set; } = Array.Empty<byte>();
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class PasswordResetTokenRepository(NpgsqlDataSource dataSource)
{
    public async Task CreateAsync(Guid userId, byte[] tokenHash, DateTimeOffset expiresAt, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            "INSERT INTO account_password_change (account_id, account_password_change_hash, account_password_change_expires_at) VALUES (@Id, @Hash, @Exp)",
            new { Id = userId, Hash = tokenHash, Exp = expiresAt });
    }

    public async Task<PasswordResetToken?> ConsumeAsync(byte[] tokenHash, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<PasswordResetToken>(
            """
            UPDATE account_password_change
               SET account_password_change_used_at = now()
             WHERE account_password_change_hash = @Hash
               AND account_password_change_used_at IS NULL
               AND account_password_change_expires_at > now()
            RETURNING account_password_change_key        AS TokenId,
                      account_id                         AS UserId,
                      account_password_change_hash       AS TokenHash,
                      account_password_change_expires_at AS ExpiresAt,
                      account_password_change_used_at    AS UsedAt,
                      account_password_change_created_at AS CreatedAt
            """,
            new { Hash = tokenHash });
    }
}
