using Dapper;
using Npgsql;

namespace Bump.Api.Auth;

public sealed class AppUser
{
    public Guid UserId { get; set; }
    public string UserEmail { get; set; } = string.Empty;
    public string UserFullName { get; set; } = string.Empty;
    public string UserTimezone { get; set; } = "UTC";
    public byte[] PasswordHash { get; set; } = Array.Empty<byte>();
    public byte[] PasswordSalt { get; set; } = Array.Empty<byte>();
    public string PasswordAlg { get; set; } = "argon2id";
    public byte[]? TotpSecret { get; set; }
    public bool TotpEnabled { get; set; }
    public string[] Roles { get; set; } = Array.Empty<string>();
    public int FailedLoginCount { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}

public sealed class AppUserRepository(NpgsqlDataSource dataSource)
{
    private const string SelectColumns = """
        SELECT account_id                 AS UserId,
               account_email              AS UserEmail,
               account_full_name          AS UserFullName,
               account_timezone           AS UserTimezone,
               account_password_hash      AS PasswordHash,
               account_password_salt      AS PasswordSalt,
               account_password_alg       AS PasswordAlg,
               account_totp_secret        AS TotpSecret,
               account_has_totp           AS TotpEnabled,
               account_roles              AS Roles,
               account_failed_login_count AS FailedLoginCount,
               account_lock_expires_at    AS LockedUntil,
               account_created_at         AS CreatedAt,
               account_updated_at         AS UpdatedAt
          FROM account
        """;

    public async Task<AppUser?> GetByEmailAsync(string email, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<AppUser>(
            SelectColumns + " WHERE lower(account_email) = lower(@Email)",
            new { Email = email });
    }

    public async Task<AppUser?> GetByIdAsync(Guid userId, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<AppUser>(
            SelectColumns + " WHERE account_id = @Id",
            new { Id = userId });
    }

    public async Task<AppUser> CreateAsync(string email, string fullName, byte[] hash, byte[] salt, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleAsync<AppUser>(
            """
            INSERT INTO account (account_email, account_full_name, account_password_hash, account_password_salt)
            VALUES (@Email, @FullName, @Hash, @Salt)
            RETURNING account_id                 AS UserId,
                      account_email              AS UserEmail,
                      account_full_name          AS UserFullName,
                      account_timezone           AS UserTimezone,
                      account_password_hash      AS PasswordHash,
                      account_password_salt      AS PasswordSalt,
                      account_password_alg       AS PasswordAlg,
                      account_totp_secret        AS TotpSecret,
                      account_has_totp           AS TotpEnabled,
                      account_roles              AS Roles,
                      account_failed_login_count AS FailedLoginCount,
                      account_lock_expires_at    AS LockedUntil,
                      account_created_at         AS CreatedAt,
                      account_updated_at         AS UpdatedAt
            """,
            new { Email = email, FullName = fullName, Hash = hash, Salt = salt });
    }

    public async Task UpdateProfileAsync(Guid userId, string fullName, string timezone, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            """
            UPDATE account
               SET account_full_name = @FullName,
                   account_timezone  = @Timezone,
                   account_updated_at     = now()
             WHERE account_id        = @Id
            """,
            new { Id = userId, FullName = fullName, Timezone = timezone });
    }

    public async Task UpdateEmailAsync(Guid userId, string email, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            """
            UPDATE account
               SET account_email = @Email,
                   account_updated_at = now()
             WHERE account_id    = @Id
            """,
            new { Id = userId, Email = email });
    }

    public async Task UpdatePasswordAsync(Guid userId, byte[] hash, byte[] salt, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            """
            UPDATE account SET account_password_hash = @Hash, account_password_salt = @Salt, account_updated_at = now()
             WHERE account_id = @Id
            """,
            new { Id = userId, Hash = hash, Salt = salt });
    }

    public async Task SetTotpAsync(Guid userId, byte[]? secret, bool enabled, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            """
            UPDATE account SET account_totp_secret = @Secret, account_has_totp = @Enabled, account_updated_at = now()
             WHERE account_id = @Id
            """,
            new { Id = userId, Secret = (object?)secret ?? DBNull.Value, Enabled = enabled });
    }

    /// <summary>
    /// Increment the per-account failed-login counter and, when the new
    /// value crosses <paramref name="threshold"/>, set <c>locked_until</c>
    /// to <c>now() + lockDuration</c>. Both updates run in a single SQL
    /// statement to avoid a TOCTOU between the read and the write.
    /// </summary>
    public async Task<(int FailedCount, DateTimeOffset? LockedUntil)> RecordFailedLoginAsync(
        Guid userId, int threshold, TimeSpan lockDuration, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<(int FailedCount, DateTimeOffset? LockedUntil)>(
            """
            UPDATE account
               SET account_failed_login_count = account_failed_login_count + 1,
                   account_lock_expires_at = CASE
                       WHEN account_failed_login_count + 1 >= @Threshold
                           THEN now() + (@LockSeconds || ' seconds')::interval
                       ELSE account_lock_expires_at
                   END,
                   account_updated_at = now()
             WHERE account_id = @Id
            RETURNING account_failed_login_count AS FailedCount,
                      account_lock_expires_at    AS LockedUntil
            """,
            new { Id = userId, Threshold = threshold, LockSeconds = (int)lockDuration.TotalSeconds });
        return row;
    }

    public async Task ResetFailedLoginAsync(Guid userId, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            """
            UPDATE account
               SET account_failed_login_count = 0,
                   account_lock_expires_at       = NULL,
                   account_updated_at         = now()
             WHERE account_id = @Id
               AND (account_failed_login_count <> 0 OR account_lock_expires_at IS NOT NULL)
            """,
            new { Id = userId });
    }
}
