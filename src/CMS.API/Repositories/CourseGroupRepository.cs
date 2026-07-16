using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public sealed class CourseGroupRepository : ICourseGroupRepository
{
    private readonly IDbConnectionFactory _factory;

    public CourseGroupRepository(IDbConnectionFactory factory) => _factory = factory;

    // Shared SELECT — no JOINs (no FKs), no RTRIM (Description is nvarchar, not nchar).
    private const string SelectList = """
        SELECT pkid        AS Pkid,
               Description  AS Description
        FROM CourseGroup
        """;

    public async Task<IEnumerable<CourseGroup>> GetAllAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList} ORDER BY pkid ASC";
        return await conn.QueryAsync<CourseGroup>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<CourseGroup>> QueryAsync(CourseGroupQuery query, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        var where = new List<string>();
        var p = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            where.Add("Description LIKE @kw");
            p.Add("kw", $"%{query.Keyword.Trim()}%");
        }

        var whereSql = where.Count > 0 ? $" WHERE {string.Join(" AND ", where)}" : "";
        var sql = $"{SelectList}{whereSql} ORDER BY pkid ASC";
        return await conn.QueryAsync<CourseGroup>(new CommandDefinition(sql, p, cancellationToken: ct));
    }

    public async Task<CourseGroup?> GetByIdAsync(short pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList} WHERE pkid = @pkid";
        return await conn.QuerySingleOrDefaultAsync<CourseGroup>(
            new CommandDefinition(sql, new { pkid }, cancellationToken: ct));
    }

    public async Task<bool> ExistsAsync(short pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM CourseGroup WHERE pkid = @pkid", new { pkid }, cancellationToken: ct));
        return count > 0;
    }

    public async Task<short> CreateAsync(CourseGroupRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        // pkid is a smallint IDENTITY — exclude it, return SCOPE_IDENTITY().
        const string insert = """
            INSERT INTO CourseGroup (Description)
            VALUES (@Description);
            SELECT CAST(SCOPE_IDENTITY() AS smallint);
            """;
        return await conn.ExecuteScalarAsync<short>(new CommandDefinition(insert, request, cancellationToken: ct));
    }

    public async Task<int> UpdateAsync(CourseGroupRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        const string update = """
            UPDATE CourseGroup
            SET Description = @Description
            WHERE pkid = @Pkid;
            """;
        return await conn.ExecuteAsync(new CommandDefinition(update, request, cancellationToken: ct));
    }

    public async Task<int> DeleteAsync(short pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM CourseGroup WHERE pkid = @pkid", new { pkid }, cancellationToken: ct));
    }
}
