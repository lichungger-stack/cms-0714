using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public sealed class CourseRepository : ICourseRepository
{
    private readonly IDbConnectionFactory _factory;

    public CourseRepository(IDbConnectionFactory factory) => _factory = factory;

    // Shared SELECT — the FK _pkid columns are aliased to their C# names, and each FK is JOINed
    // to expose its display label. CourseGroup is a LEFT JOIN (Course.CourseGroup_pkid is
    // nullable). No RTRIM anywhere: Course has no nchar columns.
    private const string SelectList = """
        SELECT c.pkid                AS Pkid,
               c.Title               AS Title,
               c.OfficialTitle       AS OfficialTitle,
               c.CourseId            AS CourseId,
               c.ProdCourseId        AS ProdCourseId,
               c.FriendlyUrl         AS FriendlyUrl,
               c.DisplayOrder        AS DisplayOrder,
               c.Partner_pkid        AS PartnerPkid,
               p.Name                AS PartnerName,
               c.CourseGroup_pkid    AS CourseGroupPkid,
               g.Description         AS CourseGroupDescription,
               c.PublishStatus_pkid  AS PublishStatusPkid,
               s.Description         AS PublishStatusDescription,
               s.IsPublished         AS IsPublished,
               c.ScheduleOn          AS ScheduleOn,
               c.ScheduleOff         AS ScheduleOff,
               c.[Hour]              AS [Hour],
               c.ListPrice           AS ListPrice,
               c.LearningCredit      AS LearningCredit,
               c.Material            AS Material,
               c.Objective           AS Objective,
               c.Target              AS Target,
               c.Prerequisites       AS Prerequisites,
               c.Outline             AS Outline,
               c.TowardCertOrExam    AS TowardCertOrExam,
               c.Note                AS Note,
               c.OtherInfo           AS OtherInfo,
               c.CanRepeat           AS CanRepeat
        FROM Course c
             INNER JOIN Partner       p ON p.pkid = c.Partner_pkid
             LEFT  JOIN CourseGroup   g ON g.pkid = c.CourseGroup_pkid
             INNER JOIN PublishStatus s ON s.pkid = c.PublishStatus_pkid
        """;

    private const string OrderBy = " ORDER BY c.DisplayOrder ASC, c.pkid ASC";

    public async Task<IEnumerable<Course>> GetAllAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList}{OrderBy}";
        return await conn.QueryAsync<Course>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<Course>> QueryAsync(CourseQuery query, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        var where = new List<string>();
        var p = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            // Deliberately excludes the long-form columns (Objective/Outline/... are
            // nvarchar(4000)/nvarchar(max) — slow to scan and rarely useful as a keyword target).
            where.Add("""
                (c.Title LIKE @kw
                 OR c.OfficialTitle LIKE @kw
                 OR c.CourseId LIKE @kw
                 OR c.ProdCourseId LIKE @kw
                 OR c.FriendlyUrl LIKE @kw)
                """);
            p.Add("kw", $"%{query.Keyword.Trim()}%");
        }

        if (query.PartnerPkid.HasValue)
        {
            where.Add("c.Partner_pkid = @PartnerPkid");
            p.Add("PartnerPkid", query.PartnerPkid.Value);
        }

        if (query.CourseGroupPkid.HasValue)
        {
            where.Add("c.CourseGroup_pkid = @CourseGroupPkid");
            p.Add("CourseGroupPkid", query.CourseGroupPkid.Value);
        }

        if (query.PublishStatusPkid.HasValue)
        {
            where.Add("c.PublishStatus_pkid = @PublishStatusPkid");
            p.Add("PublishStatusPkid", query.PublishStatusPkid.Value);
        }

        if (query.ScheduleOnFrom.HasValue)
        {
            where.Add("c.ScheduleOn >= @ScheduleOnFrom");
            p.Add("ScheduleOnFrom", query.ScheduleOnFrom.Value);
        }

        if (query.ScheduleOnTo.HasValue)
        {
            where.Add("c.ScheduleOn <= @ScheduleOnTo");
            p.Add("ScheduleOnTo", query.ScheduleOnTo.Value);
        }

        if (query.ScheduleOffFrom.HasValue)
        {
            where.Add("c.ScheduleOff >= @ScheduleOffFrom");
            p.Add("ScheduleOffFrom", query.ScheduleOffFrom.Value);
        }

        if (query.ScheduleOffTo.HasValue)
        {
            where.Add("c.ScheduleOff <= @ScheduleOffTo");
            p.Add("ScheduleOffTo", query.ScheduleOffTo.Value);
        }

        if (query.CanRepeat.HasValue)
        {
            where.Add("c.CanRepeat = @CanRepeat");
            p.Add("CanRepeat", query.CanRepeat.Value);
        }

        var whereSql = where.Count > 0 ? $" WHERE {string.Join(" AND ", where)}" : "";
        var sql = $"{SelectList}{whereSql}{OrderBy}";
        return await conn.QueryAsync<Course>(new CommandDefinition(sql, p, cancellationToken: ct));
    }

    public async Task<Course?> GetByIdAsync(int pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList} WHERE c.pkid = @pkid";
        var course = await conn.QuerySingleOrDefaultAsync<Course>(
            new CommandDefinition(sql, new { pkid }, cancellationToken: ct));
        if (course is null) return null;

        // N-N lists — separate queries on the same connection (the AppRole pattern). The list
        // and query endpoints skip these deliberately; fetching them per row would be N+1.
        var certificationPkids = await conn.QueryAsync<int>(new CommandDefinition(
            "SELECT Certification_pkid FROM CourseInCertification WHERE Course_pkid = @pkid ORDER BY Certification_pkid",
            new { pkid }, cancellationToken: ct));
        course.CertificationPkids = certificationPkids.ToList();

        var jobCategoryPkids = await conn.QueryAsync<short>(new CommandDefinition(
            "SELECT JobCategory_pkid FROM CourseJobCategories WHERE Course_pkid = @pkid ORDER BY JobCategory_pkid",
            new { pkid }, cancellationToken: ct));
        course.JobCategoryPkids = jobCategoryPkids.ToList();

        return course;
    }

    public async Task<bool> ExistsAsync(int pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM Course WHERE pkid = @pkid", new { pkid }, cancellationToken: ct));
        return count > 0;
    }

    public async Task<int> CreateAsync(CourseRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        using var tx = conn.BeginTransaction();

        // pkid is an int IDENTITY — exclude it and read back SCOPE_IDENTITY().
        const string insert = """
            INSERT INTO Course (Title, OfficialTitle, CourseId, ProdCourseId, FriendlyUrl, DisplayOrder,
                                Partner_pkid, CourseGroup_pkid, PublishStatus_pkid, ScheduleOn, ScheduleOff,
                                [Hour], ListPrice, LearningCredit, Material, Objective, Target,
                                Prerequisites, Outline, TowardCertOrExam, Note, OtherInfo, CanRepeat)
            VALUES (@Title, @OfficialTitle, @CourseId, @ProdCourseId, @FriendlyUrl, @DisplayOrder,
                    @PartnerPkid, @CourseGroupPkid, @PublishStatusPkid, @ScheduleOn, @ScheduleOff,
                    @Hour, @ListPrice, @LearningCredit, @Material, @Objective, @Target,
                    @Prerequisites, @Outline, @TowardCertOrExam, @Note, @OtherInfo, @CanRepeat);
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """;
        var pkid = await conn.ExecuteScalarAsync<int>(new CommandDefinition(insert, request, tx, cancellationToken: ct));

        // Both junctions key on the IDENTITY pkid, so the sync can only run once the INSERT has
        // handed one back — unlike AppRole, whose junction keys on a caller-supplied RoleId.
        await SyncCertificationsAsync(conn, tx, pkid, request.CertificationPkids, ct);
        await SyncJobCategoriesAsync(conn, tx, pkid, request.JobCategoryPkids, ct);

        tx.Commit();
        return pkid;
    }

    public async Task<int> UpdateAsync(CourseRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        using var tx = conn.BeginTransaction();

        const string update = """
            UPDATE Course
            SET Title = @Title,
                OfficialTitle = @OfficialTitle,
                CourseId = @CourseId,
                ProdCourseId = @ProdCourseId,
                FriendlyUrl = @FriendlyUrl,
                DisplayOrder = @DisplayOrder,
                Partner_pkid = @PartnerPkid,
                CourseGroup_pkid = @CourseGroupPkid,
                PublishStatus_pkid = @PublishStatusPkid,
                ScheduleOn = @ScheduleOn,
                ScheduleOff = @ScheduleOff,
                [Hour] = @Hour,
                ListPrice = @ListPrice,
                LearningCredit = @LearningCredit,
                Material = @Material,
                Objective = @Objective,
                Target = @Target,
                Prerequisites = @Prerequisites,
                Outline = @Outline,
                TowardCertOrExam = @TowardCertOrExam,
                Note = @Note,
                OtherInfo = @OtherInfo,
                CanRepeat = @CanRepeat
            WHERE pkid = @Pkid;
            """;
        var rows = await conn.ExecuteAsync(new CommandDefinition(update, request, tx, cancellationToken: ct));

        await SyncCertificationsAsync(conn, tx, request.Pkid, request.CertificationPkids, ct);
        await SyncJobCategoriesAsync(conn, tx, request.Pkid, request.JobCategoryPkids, ct);

        tx.Commit();
        return rows;
    }

    public async Task<int> DeleteAsync(int pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        // Both junction FKs are ON DELETE CASCADE, so their rows go with the course — no manual
        // cleanup needed (AppRole has to do that itself; its junction FK has no cascade).
        // CourseFAQ / CourseRelatedLink / HotCourse have no cascade and will raise SQL 547,
        // which the controller maps to 409.
        return await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM Course WHERE pkid = @pkid", new { pkid }, cancellationToken: ct));
    }

    // N-N sync: delete-then-reinsert the CourseInCertification rows for this course.
    private static async Task SyncCertificationsAsync(
        IDbConnection conn, IDbTransaction tx, int pkid, List<int> certificationPkids, CancellationToken ct)
    {
        await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM CourseInCertification WHERE Course_pkid = @pkid", new { pkid }, tx, cancellationToken: ct));

        var distinct = certificationPkids.Distinct().ToList();
        if (distinct.Count == 0) return;

        const string insert = """
            INSERT INTO CourseInCertification (Course_pkid, Certification_pkid)
            VALUES (@CoursePkid, @CertificationPkid);
            """;
        var rows = distinct.Select(id => new { CoursePkid = pkid, CertificationPkid = id });
        await conn.ExecuteAsync(new CommandDefinition(insert, rows, tx, cancellationToken: ct));
    }

    // N-N sync: delete-then-reinsert the CourseJobCategories rows for this course.
    private static async Task SyncJobCategoriesAsync(
        IDbConnection conn, IDbTransaction tx, int pkid, List<short> jobCategoryPkids, CancellationToken ct)
    {
        await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM CourseJobCategories WHERE Course_pkid = @pkid", new { pkid }, tx, cancellationToken: ct));

        var distinct = jobCategoryPkids.Distinct().ToList();
        if (distinct.Count == 0) return;

        const string insert = """
            INSERT INTO CourseJobCategories (Course_pkid, JobCategory_pkid)
            VALUES (@CoursePkid, @JobCategoryPkid);
            """;
        var rows = distinct.Select(id => new { CoursePkid = pkid, JobCategoryPkid = id });
        await conn.ExecuteAsync(new CommandDefinition(insert, rows, tx, cancellationToken: ct));
    }
}
