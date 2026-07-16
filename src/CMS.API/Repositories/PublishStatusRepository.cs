using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public sealed class PublishStatusRepository : IPublishStatusRepository
{
    private readonly IDbConnectionFactory _factory;

    public PublishStatusRepository(IDbConnectionFactory factory) => _factory = factory;

    // Shared SELECT — no JOINs, no RTRIM (Description is nvarchar, not nchar).
    private const string SelectList = """
        SELECT pkid           AS Pkid,
               Description     AS Description,
               IsDraft         AS IsDraft,
               IsPublished     AS IsPublished,
               IsDiscontinued  AS IsDiscontinued
        FROM PublishStatus
        """;

    public async Task<IEnumerable<PublishStatus>> GetAllAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList} ORDER BY pkid ASC";
        return await conn.QueryAsync<PublishStatus>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<PublishStatus>> QueryAsync(PublishStatusQuery query, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        var where = new List<string>();
        var p = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            where.Add("Description LIKE @kw");
            p.Add("kw", $"%{query.Keyword.Trim()}%");
        }

        if (query.IsDraft.HasValue)
        {
            where.Add("IsDraft = @IsDraft");
            p.Add("IsDraft", query.IsDraft.Value);
        }

        if (query.IsPublished.HasValue)
        {
            where.Add("IsPublished = @IsPublished");
            p.Add("IsPublished", query.IsPublished.Value);
        }

        if (query.IsDiscontinued.HasValue)
        {
            where.Add("IsDiscontinued = @IsDiscontinued");
            p.Add("IsDiscontinued", query.IsDiscontinued.Value);
        }

        var whereSql = where.Count > 0 ? $" WHERE {string.Join(" AND ", where)}" : "";
        var sql = $"{SelectList}{whereSql} ORDER BY pkid ASC";
        return await conn.QueryAsync<PublishStatus>(new CommandDefinition(sql, p, cancellationToken: ct));
    }

    public async Task<PublishStatus?> GetByIdAsync(byte pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList} WHERE pkid = @pkid";
        return await conn.QuerySingleOrDefaultAsync<PublishStatus>(
            new CommandDefinition(sql, new { pkid }, cancellationToken: ct));
    }

    public async Task<bool> ExistsAsync(byte pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM PublishStatus WHERE pkid = @pkid", new { pkid }, cancellationToken: ct));
        return count > 0;
    }

    public async Task<int> CreateAsync(PublishStatusRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        // pkid is user-supplied (tinyint, not IDENTITY) — include it, no SCOPE_IDENTITY().
        const string insert = """
            INSERT INTO PublishStatus (pkid, Description, IsDraft, IsPublished, IsDiscontinued)
            VALUES (@Pkid, @Description, @IsDraft, @IsPublished, @IsDiscontinued);
            """;
        return await conn.ExecuteAsync(new CommandDefinition(insert, request, cancellationToken: ct));
    }

    public async Task<int> UpdateAsync(PublishStatusRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        const string update = """
            UPDATE PublishStatus
            SET Description = @Description,
                IsDraft = @IsDraft,
                IsPublished = @IsPublished,
                IsDiscontinued = @IsDiscontinued
            WHERE pkid = @Pkid;
            """;
        return await conn.ExecuteAsync(new CommandDefinition(update, request, cancellationToken: ct));
    }

    public async Task<int> DeleteAsync(byte pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM PublishStatus WHERE pkid = @pkid", new { pkid }, cancellationToken: ct));
    }
}
