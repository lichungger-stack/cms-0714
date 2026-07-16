using System.Text.Json;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public sealed class AuthRepository : IAuthRepository
{
    private readonly IDbConnectionFactory _factory;

    public AuthRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task<AuthenticatedUser?> ValidateCredentialsAsync(
        string userId, string password, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        // All three checks run in one statement, and PasswordHash is compared here rather than
        // selected — it must never leave the database (docs/backend-conventions.md). A miss on
        // any check yields no row, so the caller gets a single undifferentiated null.
        const string sql = """
            SELECT u.UserId   AS UserId,
                   u.UserName AS UserName
            FROM AppUser u
            WHERE u.UserId = @userId
              AND u.IsActive = 1
              AND u.PasswordHash = @passwordHash
            """;

        var user = await conn.QuerySingleOrDefaultAsync<AuthenticatedUser>(new CommandDefinition(
            sql,
            new { userId, passwordHash = PasswordHasher.Sha256Hex(password) },
            cancellationToken: ct));
        if (user is null) return null;

        var roleIds = await conn.QueryAsync<string>(new CommandDefinition(
            "SELECT RoleId FROM AppUserRole WHERE UserId = @userId ORDER BY RoleId",
            new { userId = user.UserId }, cancellationToken: ct));
        user.RoleIds = roleIds.ToList();
        return user;
    }

    public async Task<bool> UpdateUserNameAsync(string userId, string userName, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        // UserName is the whole SET clause. PasswordHash and IsActive are not listed here (the
        // server-managed-column rule), and RoleId lives in AppUserRole, which this statement
        // cannot reach — so the only thing this endpoint can change is the display name.
        const string sql = "UPDATE AppUser SET UserName = @userName WHERE UserId = @userId";

        var affected = await conn.ExecuteAsync(new CommandDefinition(
            sql, new { userId, userName }, cancellationToken: ct));

        return affected > 0;
    }

    public async Task<bool> VerifyPasswordAsync(string userId, string password, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        // The same predicate as ValidateCredentialsAsync, and for the same reason: PasswordHash is
        // compared here rather than selected. `SELECT 1` means even a match returns no password
        // material — only the fact that one exists.
        const string sql = """
            SELECT 1
            FROM AppUser
            WHERE UserId = @userId
              AND IsActive = 1
              AND PasswordHash = @passwordHash
            """;

        var match = await conn.ExecuteScalarAsync<int?>(new CommandDefinition(
            sql,
            new { userId, passwordHash = PasswordHasher.Sha256Hex(password) },
            cancellationToken: ct));

        return match is not null;
    }

    public async Task<bool> ChangePasswordAsync(
        string userId, string currentPassword, string newPassword, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        // The current hash stays in the WHERE clause even though the controller has already called
        // VerifyPasswordAsync: that collapses the check and the write into one atomic statement, so
        // a password changed in the gap between the two cannot be clobbered by this request. It is
        // also what keeps the comparison in SQL, where the hash never has to be selected out.
        //
        // IsActive = 1 matches login's predicate: an account that cannot log in has no business
        // having its credentials rewritten, even by a token issued before it was deactivated.
        //
        // PasswordHash and PasswordUpdatedTime are the whole SET clause — UserName, IsActive and
        // the AppUserRole rows are all unreachable from here, so this endpoint cannot rename
        // anyone, reactivate anyone, or grant a role.
        const string sql = """
            UPDATE AppUser
            SET PasswordHash = @newPasswordHash,
                PasswordUpdatedTime = @passwordUpdatedTime
            WHERE UserId = @userId
              AND IsActive = 1
              AND PasswordHash = @currentPasswordHash
            """;

        var affected = await conn.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                userId,
                currentPasswordHash = PasswordHasher.Sha256Hex(currentPassword),
                newPasswordHash = PasswordHasher.Sha256Hex(newPassword),
                // DateTime.Now, not UtcNow — PasswordUpdatedTime is local time everywhere else it
                // is written (AppUserRepository's create and reset-password), and a column with two
                // timezones in it is worse than one with the wrong timezone.
                passwordUpdatedTime = DateTime.Now,
            },
            cancellationToken: ct));

        return affected > 0;
    }

    public async Task<string> GetSigningKeyAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        var json = await conn.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT configValue FROM SysConfig WHERE configKey = 'appConfig'", cancellationToken: ct));
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException("SysConfig 'appConfig' is missing.");

        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("symmetricSecurityKey", out var key)
            || key.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(key.GetString()))
        {
            // Deliberately says nothing about the value itself — this message can reach a log.
            throw new InvalidOperationException(
                "SysConfig 'appConfig' has no usable 'symmetricSecurityKey' string.");
        }

        return key.GetString()!;
    }
}
