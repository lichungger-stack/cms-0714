using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public sealed class AppRoleRepository : IAppRoleRepository
{
    private readonly IDbConnectionFactory _factory;

    public AppRoleRepository(IDbConnectionFactory factory) => _factory = factory;

    // Shared SELECT — includes the UserCount subquery over the AppUserRole junction.
    private const string SelectList = """
        SELECT r.pkid            AS Pkid,
               r.RoleId          AS RoleId,
               r.RoleName        AS RoleName,
               r.PermissionLevel AS PermissionLevel,
               r.Description     AS Description,
               (SELECT COUNT(*) FROM AppUserRole ur WHERE ur.RoleId = r.RoleId) AS UserCount
        FROM AppRole r
        """;

    public async Task<IEnumerable<AppRole>> GetAllAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList} ORDER BY r.RoleId ASC";
        return await conn.QueryAsync<AppRole>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<AppRole>> QueryAsync(AppRoleQuery query, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        var where = new List<string>();
        var p = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            where.Add("(r.RoleId LIKE @kw OR r.RoleName LIKE @kw OR r.Description LIKE @kw)");
            p.Add("kw", $"%{query.Keyword.Trim()}%");
        }

        if (query.PermissionLevel.HasValue)
        {
            where.Add("r.PermissionLevel = @PermissionLevel");
            p.Add("PermissionLevel", query.PermissionLevel.Value);
        }

        var whereSql = where.Count > 0 ? $" WHERE {string.Join(" AND ", where)}" : "";
        var sql = $"{SelectList}{whereSql} ORDER BY r.RoleId ASC";
        return await conn.QueryAsync<AppRole>(new CommandDefinition(sql, p, cancellationToken: ct));
    }

    public async Task<AppRole?> GetByIdAsync(string roleId, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList} WHERE r.RoleId = @roleId";
        var role = await conn.QuerySingleOrDefaultAsync<AppRole>(
            new CommandDefinition(sql, new { roleId }, cancellationToken: ct));
        if (role is null) return null;

        var userIds = await conn.QueryAsync<string>(new CommandDefinition(
            "SELECT UserId FROM AppUserRole WHERE RoleId = @roleId ORDER BY UserId",
            new { roleId }, cancellationToken: ct));
        role.UserIds = userIds.ToList();
        return role;
    }

    public async Task<bool> ExistsAsync(string roleId, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppRole WHERE RoleId = @roleId", new { roleId }, cancellationToken: ct));
        return count > 0;
    }

    public async Task<int> CreateAsync(AppRoleRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        using var tx = conn.BeginTransaction();

        const string insert = """
            INSERT INTO AppRole (RoleId, RoleName, PermissionLevel, Description)
            VALUES (@RoleId, @RoleName, @PermissionLevel, @Description);
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """;
        var pkid = await conn.ExecuteScalarAsync<int>(new CommandDefinition(insert, request, tx, cancellationToken: ct));

        await SyncUsersAsync(conn, tx, request.RoleId, request.UserIds, ct);
        tx.Commit();
        return pkid;
    }

    public async Task<int> UpdateAsync(AppRoleRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        using var tx = conn.BeginTransaction();

        const string update = """
            UPDATE AppRole
            SET RoleName = @RoleName,
                PermissionLevel = @PermissionLevel,
                Description = @Description
            WHERE RoleId = @RoleId;
            """;
        var rows = await conn.ExecuteAsync(new CommandDefinition(update, request, tx, cancellationToken: ct));

        await SyncUsersAsync(conn, tx, request.RoleId, request.UserIds, ct);
        tx.Commit();
        return rows;
    }

    public async Task<int> DeleteAsync(string roleId, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        using var tx = conn.BeginTransaction();

        // Remove junction rows first (FK_AppUserRole_AppRole).
        await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM AppUserRole WHERE RoleId = @roleId", new { roleId }, tx, cancellationToken: ct));
        var rows = await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM AppRole WHERE RoleId = @roleId", new { roleId }, tx, cancellationToken: ct));

        tx.Commit();
        return rows;
    }

    // N-N sync: delete-then-reinsert the AppUserRole rows for this role.
    private static async Task SyncUsersAsync(
        IDbConnection conn, IDbTransaction tx, string roleId, List<string> userIds, CancellationToken ct)
    {
        await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM AppUserRole WHERE RoleId = @roleId", new { roleId }, tx, cancellationToken: ct));

        var distinct = userIds.Where(u => !string.IsNullOrWhiteSpace(u)).Distinct().ToList();
        if (distinct.Count == 0) return;

        const string insert = "INSERT INTO AppUserRole (UserId, RoleId) VALUES (@UserId, @RoleId);";
        var rows = distinct.Select(u => new { UserId = u, RoleId = roleId });
        await conn.ExecuteAsync(new CommandDefinition(insert, rows, tx, cancellationToken: ct));
    }
}
