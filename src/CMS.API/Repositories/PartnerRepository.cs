using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public sealed class PartnerRepository : IPartnerRepository
{
    private readonly IDbConnectionFactory _factory;

    public PartnerRepository(IDbConnectionFactory factory) => _factory = factory;

    // Shared SELECT — no JOINs (no FKs), no RTRIM (all columns are nvarchar/varchar, not nchar).
    private const string SelectList = """
        SELECT pkid                    AS Pkid,
               Name                    AS Name,
               AppKey                  AS AppKey,
               NameOnPartnerMenu       AS NameOnPartnerMenu,
               NameOnCourseDetailPage  AS NameOnCourseDetailPage,
               DisplayOrder            AS DisplayOrder,
               ImageFilename           AS ImageFilename
        FROM Partner
        """;

    public async Task<IEnumerable<Partner>> GetAllAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList} ORDER BY DisplayOrder ASC, pkid ASC";
        return await conn.QueryAsync<Partner>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<Partner>> QueryAsync(PartnerQuery query, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        var where = new List<string>();
        var p = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            where.Add("""
                (Name LIKE @kw
                 OR AppKey LIKE @kw
                 OR NameOnPartnerMenu LIKE @kw
                 OR NameOnCourseDetailPage LIKE @kw)
                """);
            p.Add("kw", $"%{query.Keyword.Trim()}%");
        }

        var whereSql = where.Count > 0 ? $" WHERE {string.Join(" AND ", where)}" : "";
        var sql = $"{SelectList}{whereSql} ORDER BY DisplayOrder ASC, pkid ASC";
        return await conn.QueryAsync<Partner>(new CommandDefinition(sql, p, cancellationToken: ct));
    }

    public async Task<Partner?> GetByIdAsync(short pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList} WHERE pkid = @pkid";
        return await conn.QuerySingleOrDefaultAsync<Partner>(
            new CommandDefinition(sql, new { pkid }, cancellationToken: ct));
    }

    public async Task<bool> ExistsAsync(short pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM Partner WHERE pkid = @pkid", new { pkid }, cancellationToken: ct));
        return count > 0;
    }

    public async Task<short> CreateAsync(PartnerRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        // pkid is a smallint IDENTITY — exclude it, return SCOPE_IDENTITY().
        const string insert = """
            INSERT INTO Partner (Name, AppKey, NameOnPartnerMenu, NameOnCourseDetailPage,
                                 DisplayOrder, ImageFilename)
            VALUES (@Name, @AppKey, @NameOnPartnerMenu, @NameOnCourseDetailPage,
                    @DisplayOrder, @ImageFilename);
            SELECT CAST(SCOPE_IDENTITY() AS smallint);
            """;
        return await conn.ExecuteScalarAsync<short>(new CommandDefinition(insert, request, cancellationToken: ct));
    }

    public async Task<int> UpdateAsync(PartnerRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        const string update = """
            UPDATE Partner
            SET Name = @Name,
                AppKey = @AppKey,
                NameOnPartnerMenu = @NameOnPartnerMenu,
                NameOnCourseDetailPage = @NameOnCourseDetailPage,
                DisplayOrder = @DisplayOrder,
                ImageFilename = @ImageFilename
            WHERE pkid = @Pkid;
            """;
        return await conn.ExecuteAsync(new CommandDefinition(update, request, cancellationToken: ct));
    }

    public async Task<int> DeleteAsync(short pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM Partner WHERE pkid = @pkid", new { pkid }, cancellationToken: ct));
    }
}
