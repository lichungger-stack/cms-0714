using System.Data;
using System.Text.Json;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public sealed class AppUserRepository : IAppUserRepository
{
    private readonly IDbConnectionFactory _factory;

    public AppUserRepository(IDbConnectionFactory factory) => _factory = factory;

    // Shared SELECT — includes the RoleCount subquery over the AppUserRole junction.
    // PasswordHash is never selected: it is a backend-only column that must not reach clients.
    private const string SelectList = """
        SELECT u.pkid                AS Pkid,
               u.UserId              AS UserId,
               u.UserName            AS UserName,
               u.IsActive            AS IsActive,
               u.PasswordUpdatedTime AS PasswordUpdatedTime,
               (SELECT COUNT(*) FROM AppUserRole ur WHERE ur.UserId = u.UserId) AS RoleCount
        FROM AppUser u
        """;

    public async Task<IEnumerable<AppUser>> GetAllAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList} ORDER BY u.UserId ASC";
        return await conn.QueryAsync<AppUser>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<AppUser>> QueryAsync(AppUserQuery query, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        var where = new List<string>();
        var p = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            where.Add("(u.UserId LIKE @kw OR u.UserName LIKE @kw)");
            p.Add("kw", $"%{query.Keyword.Trim()}%");
        }

        if (query.IsActive.HasValue)
        {
            where.Add("u.IsActive = @IsActive");
            p.Add("IsActive", query.IsActive.Value);
        }

        var whereSql = where.Count > 0 ? $" WHERE {string.Join(" AND ", where)}" : "";
        var sql = $"{SelectList}{whereSql} ORDER BY u.UserId ASC";
        return await conn.QueryAsync<AppUser>(new CommandDefinition(sql, p, cancellationToken: ct));
    }

    public async Task<AppUser?> GetByIdAsync(string userId, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList} WHERE u.UserId = @userId";
        var user = await conn.QuerySingleOrDefaultAsync<AppUser>(
            new CommandDefinition(sql, new { userId }, cancellationToken: ct));
        if (user is null) return null;

        var roleIds = await conn.QueryAsync<string>(new CommandDefinition(
            "SELECT RoleId FROM AppUserRole WHERE UserId = @userId ORDER BY RoleId",
            new { userId }, cancellationToken: ct));
        user.RoleIds = roleIds.ToList();
        return user;
    }

    public async Task<bool> ExistsAsync(string userId, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppUser WHERE UserId = @userId", new { userId }, cancellationToken: ct));
        return count > 0;
    }

    public async Task<int> CreateAsync(AppUserRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        using var tx = conn.BeginTransaction();

        var passwordHash = await ResolveDefaultPasswordHashAsync(conn, tx, ct);

        const string insert = """
            INSERT INTO AppUser (UserId, UserName, IsActive, PasswordHash, PasswordUpdatedTime)
            VALUES (@UserId, @UserName, @IsActive, @PasswordHash, @PasswordUpdatedTime);
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """;
        var pkid = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            insert,
            new
            {
                request.UserId,
                request.UserName,
                request.IsActive,
                PasswordHash = passwordHash,
                PasswordUpdatedTime = DateTime.Now,
            },
            tx, cancellationToken: ct));

        await SyncRolesAsync(conn, tx, request.UserId, request.RoleIds, ct);
        tx.Commit();
        return pkid;
    }

    public async Task<int> UpdateAsync(AppUserRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        using var tx = conn.BeginTransaction();

        // PasswordHash / PasswordUpdatedTime are deliberately not touched here.
        const string update = """
            UPDATE AppUser
            SET UserName = @UserName,
                IsActive = @IsActive
            WHERE UserId = @UserId;
            """;
        var rows = await conn.ExecuteAsync(new CommandDefinition(update, request, tx, cancellationToken: ct));

        await SyncRolesAsync(conn, tx, request.UserId, request.RoleIds, ct);
        tx.Commit();
        return rows;
    }

    public async Task<int> DeleteAsync(string userId, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        using var tx = conn.BeginTransaction();

        // Remove junction rows first (FK_AppUserRole_AppUser is not ON DELETE CASCADE).
        await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM AppUserRole WHERE UserId = @userId", new { userId }, tx, cancellationToken: ct));
        var rows = await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM AppUser WHERE UserId = @userId", new { userId }, tx, cancellationToken: ct));

        tx.Commit();
        return rows;
    }

    public async Task<int> ResetPasswordAsync(string userId, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        using var tx = conn.BeginTransaction();

        var passwordHash = await ResolveDefaultPasswordHashAsync(conn, tx, ct);

        const string update = """
            UPDATE AppUser
            SET PasswordHash = @PasswordHash, PasswordUpdatedTime = @PasswordUpdatedTime
            WHERE UserId = @UserId;
            """;
        var rows = await conn.ExecuteAsync(new CommandDefinition(
            update,
            new { UserId = userId, PasswordHash = passwordHash, PasswordUpdatedTime = DateTime.Now },
            tx, cancellationToken: ct));

        tx.Commit();
        return rows;
    }

    // N-N sync: delete-then-reinsert the AppUserRole rows for this user.
    private static async Task SyncRolesAsync(
        IDbConnection conn, IDbTransaction tx, string userId, List<string> roleIds, CancellationToken ct)
    {
        await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM AppUserRole WHERE UserId = @userId", new { userId }, tx, cancellationToken: ct));

        var distinct = roleIds.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
        if (distinct.Count == 0) return;

        const string insert = "INSERT INTO AppUserRole (UserId, RoleId) VALUES (@UserId, @RoleId);";
        var rows = distinct.Select(r => new { UserId = userId, RoleId = r });
        await conn.ExecuteAsync(new CommandDefinition(insert, rows, tx, cancellationToken: ct));
    }

    // Reads the default password from SysConfig.appConfig (a JSON blob) and SHA-256 hashes it.
    // Read at reset time, never cached: an operator changing the default in SysConfig expects the
    // next reset to use it, and this API has no cache-invalidation path to offer instead.
    private static async Task<string> ResolveDefaultPasswordHashAsync(
        IDbConnection conn, IDbTransaction tx, CancellationToken ct)
    {
        var json = await conn.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT configValue FROM SysConfig WHERE configKey = 'appConfig'", transaction: tx, cancellationToken: ct));

        return DefaultPasswordHashFrom(json);
    }

    /// <summary>
    /// The SysConfig <c>appConfig</c> blob to a stored password hash: parse the JSON, take
    /// <c>defaultPassword</c>, SHA-256 it. Everything about the default-password rule that is not
    /// SQL lives here.
    /// </summary>
    /// <remarks>
    /// Split out of <see cref="ResolveDefaultPasswordHashAsync"/> and made internal so
    /// <c>AppUserDefaultPasswordTests</c> can pin the rule as a pure function. The repository's SQL
    /// has no automated coverage (see <c>docs/backend-conventions.md</c>) and a live DB cannot be
    /// assumed in a test run — but the JSON-to-hash half needs no database, and it is the half that
    /// decides what actually lands in <c>PasswordHash</c>. Keeping it callable without a connection
    /// is the difference between testing this rule and merely smoke-testing it.
    /// <para>
    /// It hashes through <see cref="PasswordHasher.Sha256Hex"/> rather than its own SHA-256 so that
    /// a password reset here and a login check in <c>AuthRepository</c> can never disagree on what
    /// the stored hash should look like — two copies drifting apart would reject the very password
    /// this method just set.
    /// </para>
    /// <para>
    /// The default password is deliberately <b>not</b> run through <c>PasswordPolicy</c>: it is an
    /// operator's choice, not a caller's, and refusing to reset because the configured default is
    /// weak would strand the user with no password they know rather than prompt anyone to pick a
    /// better one.
    /// </para>
    /// </remarks>
    internal static string DefaultPasswordHashFrom(string? configValue)
    {
        if (string.IsNullOrWhiteSpace(configValue))
            throw new InvalidOperationException("SysConfig 'appConfig' is missing.");

        using var doc = JsonDocument.Parse(configValue);
        if (!doc.RootElement.TryGetProperty("defaultPassword", out var pwd) || pwd.ValueKind != JsonValueKind.String)
            throw new InvalidOperationException("SysConfig 'appConfig' has no 'defaultPassword' string.");

        var password = pwd.GetString()!;
        // An empty default would hash cleanly and silently set every reset user's password to "" —
        // a configuration mistake worth failing loudly on rather than propagating into a row.
        if (password.Length == 0)
            throw new InvalidOperationException("SysConfig 'appConfig' has an empty 'defaultPassword'.");

        return PasswordHasher.Sha256Hex(password);
    }
}
