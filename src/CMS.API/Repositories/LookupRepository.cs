using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public sealed class LookupRepository : ILookupRepository
{
    private readonly IDbConnectionFactory _factory;

    public LookupRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task<IEnumerable<AppUserLookup>> GetAppUsersAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        const string sql = "SELECT UserId, UserName FROM AppUser ORDER BY UserName ASC";
        return await conn.QueryAsync<AppUserLookup>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<AppRoleLookup>> GetAppRolesAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        const string sql = "SELECT RoleId, RoleName FROM AppRole ORDER BY RoleName ASC";
        return await conn.QueryAsync<AppRoleLookup>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<PublishStatusLookup>> GetPublishStatusesAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        const string sql = "SELECT pkid AS Pkid, Description FROM PublishStatus ORDER BY pkid ASC";
        return await conn.QueryAsync<PublishStatusLookup>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<PartnerLookup>> GetPartnersAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        const string sql = "SELECT pkid AS Pkid, Name FROM Partner ORDER BY DisplayOrder ASC, pkid ASC";
        return await conn.QueryAsync<PartnerLookup>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<CourseGroupLookup>> GetCourseGroupsAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        const string sql = "SELECT pkid AS Pkid, Description FROM CourseGroup ORDER BY pkid ASC";
        return await conn.QueryAsync<CourseGroupLookup>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<CertificationLookup>> GetCertificationsAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        // Certification.Title is nchar(100) NULL — RTRIM the padding and coalesce the nulls.
        // Title alone is ambiguous across partners, so the label carries the partner name too.
        const string sql = """
            SELECT c.pkid                     AS Pkid,
                   RTRIM(ISNULL(c.Title, '')) AS Title,
                   p.Name                     AS PartnerName
            FROM Certification c
                 INNER JOIN Partner p ON p.pkid = c.Partner_pkid
            ORDER BY p.DisplayOrder ASC, RTRIM(ISNULL(c.Title, '')) ASC
            """;
        return await conn.QueryAsync<CertificationLookup>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<JobCategoryLookup>> GetJobCategoriesAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        const string sql = "SELECT pkid AS Pkid, Description FROM JobCategory ORDER BY Description ASC";
        return await conn.QueryAsync<JobCategoryLookup>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<TrainingCenterLookup>> GetTrainingCentersAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        // DisplayOrder drives the tab order on the FeaturedPromoItem board.
        const string sql = "SELECT pkid AS Pkid, Name FROM TrainingCenter ORDER BY DisplayOrder ASC, pkid ASC";
        return await conn.QueryAsync<TrainingCenterLookup>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<PromoCodeLookup>> GetPromoCodesAsync(
        string? term, int take = 20, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        // Unlike the other lookups this one is a search, not a full list: Promotion2 grows without
        // bound, so the autocomplete filters server-side and takes only the first @take matches.
        var trimmed = term?.Trim();
        var sql = $"""
            SELECT TOP (@take)
                   pkid          AS Pkid,
                   PromoCode     AS PromoCode,
                   Topic         AS Topic,
                   [Description] AS [Description]
            FROM Promotion2
            {(string.IsNullOrWhiteSpace(trimmed) ? "" : "WHERE PromoCode LIKE @term")}
            ORDER BY PromoCode ASC
            """;
        return await conn.QueryAsync<PromoCodeLookup>(new CommandDefinition(
            sql, new { take, term = $"%{trimmed}%" }, cancellationToken: ct));
    }
}
