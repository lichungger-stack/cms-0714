using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public sealed class FeaturedPromoItemRepository : IFeaturedPromoItemRepository
{
    /// <summary>
    /// Parking slot used for the two-step swap in <see cref="MoveToSlotAsync"/>. Real slots are
    /// 1..3, so 0 never collides with a live row under the UNIQUE constraint, and it only ever
    /// exists inside the swap transaction.
    /// </summary>
    private const byte ParkingSlot = 0;

    /// <summary>The slot coordinates of one row — all <see cref="MoveToSlotAsync"/> needs to find its neighbour.</summary>
    private sealed record SlotRow(DateOnly ScheduleOn, short TrainingCenterPkid, byte Slot);

    private readonly IDbConnectionFactory _factory;

    public FeaturedPromoItemRepository(IDbConnectionFactory factory) => _factory = factory;

    // Shared SELECT — the FK _pkid columns are aliased to their C# names, and each FK is JOINed
    // to expose its display label (the board shows Promotion2.PromoCode, never Promotion_pkid).
    // Both FKs are NOT NULL, so both JOINs are INNER. No RTRIM: no nchar columns here.
    private const string SelectList = """
        SELECT f.pkid                AS Pkid,
               f.ScheduleOn          AS ScheduleOn,
               f.TrainingCenter_pkid AS TrainingCenterPkid,
               t.Name                AS TrainingCenterName,
               f.Slot                AS Slot,
               f.Promotion_pkid      AS PromotionPkid,
               p.PromoCode           AS PromoCode,
               f.Topic               AS Topic,
               f.[Description]       AS [Description]
        FROM FeaturedPromoItem f
             INNER JOIN TrainingCenter t ON t.pkid = f.TrainingCenter_pkid
             INNER JOIN Promotion2     p ON p.pkid = f.Promotion_pkid
        """;

    private const string OrderBy = " ORDER BY f.ScheduleOn ASC, t.DisplayOrder ASC, f.Slot ASC";

    public async Task<IEnumerable<FeaturedPromoItem>> GetAllAsync(CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList}{OrderBy}";
        return await conn.QueryAsync<FeaturedPromoItem>(new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<IEnumerable<FeaturedPromoItem>> QueryAsync(
        FeaturedPromoItemQuery query, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        var where = new List<string>();
        var p = new DynamicParameters();

        if (query.TrainingCenterPkid.HasValue)
        {
            where.Add("f.TrainingCenter_pkid = @TrainingCenterPkid");
            p.Add("TrainingCenterPkid", query.TrainingCenterPkid.Value);
        }

        if (query.WeekStart.HasValue)
        {
            // WeekStart arrives already snapped to a Monday (the controller does it), so the
            // window is simply Monday..Monday+6. Inclusive on both ends — ScheduleOn is a `date`,
            // so there is no time component to spill past the Sunday boundary.
            where.Add("f.ScheduleOn BETWEEN @WeekStart AND @WeekEnd");
            p.Add("WeekStart", query.WeekStart.Value);
            p.Add("WeekEnd", query.WeekStart.Value.AddDays(6));
        }

        var whereSql = where.Count > 0 ? $" WHERE {string.Join(" AND ", where)}" : "";
        var sql = $"{SelectList}{whereSql}{OrderBy}";
        return await conn.QueryAsync<FeaturedPromoItem>(new CommandDefinition(sql, p, cancellationToken: ct));
    }

    public async Task<FeaturedPromoItem?> GetByIdAsync(int pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var sql = $"{SelectList} WHERE f.pkid = @pkid";
        return await conn.QuerySingleOrDefaultAsync<FeaturedPromoItem>(
            new CommandDefinition(sql, new { pkid }, cancellationToken: ct));
    }

    public async Task<bool> ExistsAsync(int pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        var count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM FeaturedPromoItem WHERE pkid = @pkid", new { pkid }, cancellationToken: ct));
        return count > 0;
    }

    public async Task<bool> SlotTakenAsync(
        DateOnly scheduleOn, short trainingCenterPkid, byte slot, int? excludePkid = null,
        CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        const string sql = """
            SELECT COUNT(1)
            FROM FeaturedPromoItem
            WHERE ScheduleOn = @scheduleOn
              AND TrainingCenter_pkid = @trainingCenterPkid
              AND Slot = @slot
              AND (@excludePkid IS NULL OR pkid <> @excludePkid);
            """;
        var count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            sql, new { scheduleOn, trainingCenterPkid, slot, excludePkid }, cancellationToken: ct));
        return count > 0;
    }

    public async Task<int> CreateAsync(FeaturedPromoItemRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);

        // pkid is an int IDENTITY — exclude it and read back SCOPE_IDENTITY(). No transaction:
        // FeaturedPromoItem has no junction tables, so this is a single statement.
        const string insert = """
            INSERT INTO FeaturedPromoItem (ScheduleOn, TrainingCenter_pkid, Slot, Promotion_pkid, Topic, [Description])
            VALUES (@ScheduleOn, @TrainingCenterPkid, @Slot, @PromotionPkid, @Topic, @Description);
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """;
        return await conn.ExecuteScalarAsync<int>(
            new CommandDefinition(insert, request, cancellationToken: ct));
    }

    public async Task<int> UpdateAsync(FeaturedPromoItemRequest request, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        const string update = """
            UPDATE FeaturedPromoItem
            SET ScheduleOn = @ScheduleOn,
                TrainingCenter_pkid = @TrainingCenterPkid,
                Slot = @Slot,
                Promotion_pkid = @PromotionPkid,
                Topic = @Topic,
                [Description] = @Description
            WHERE pkid = @Pkid;
            """;
        return await conn.ExecuteAsync(new CommandDefinition(update, request, cancellationToken: ct));
    }

    public async Task<int> MoveToSlotAsync(int pkid, byte targetSlot, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        using var tx = conn.BeginTransaction();

        // The row's own day/centre bounds the move — a slot number only means anything within one
        // (ScheduleOn, TrainingCenter_pkid) group.
        var current = await conn.QuerySingleOrDefaultAsync<SlotRow>(new CommandDefinition(
            """
            SELECT ScheduleOn                AS ScheduleOn,
                   TrainingCenter_pkid       AS TrainingCenterPkid,
                   Slot                      AS Slot
            FROM FeaturedPromoItem WHERE pkid = @pkid;
            """,
            new { pkid }, tx, cancellationToken: ct));
        if (current is null) return 0;

        var (scheduleOn, trainingCenterPkid, sourceSlot) = (current.ScheduleOn, current.TrainingCenterPkid, current.Slot);
        if (sourceSlot == targetSlot) return 0;

        var occupantPkid = await conn.ExecuteScalarAsync<int?>(new CommandDefinition(
            """
            SELECT pkid FROM FeaturedPromoItem
            WHERE ScheduleOn = @scheduleOn AND TrainingCenter_pkid = @trainingCenterPkid AND Slot = @targetSlot;
            """,
            new { scheduleOn, trainingCenterPkid, targetSlot }, tx, cancellationToken: ct));

        const string setSlot = "UPDATE FeaturedPromoItem SET Slot = @slot WHERE pkid = @pkid";

        if (occupantPkid is null)
        {
            var moved = await conn.ExecuteAsync(new CommandDefinition(
                setSlot, new { slot = targetSlot, pkid }, tx, cancellationToken: ct));
            tx.Commit();
            return moved;
        }

        // Straight swap would trip IX_FeaturedPromoItem_UniqueDateLocSlot mid-statement, so park
        // the occupant on slot 0 first. All three writes share the transaction, so the parked
        // state is never visible outside it.
        var rows = await conn.ExecuteAsync(new CommandDefinition(
            setSlot, new { slot = ParkingSlot, pkid = occupantPkid.Value }, tx, cancellationToken: ct));
        rows += await conn.ExecuteAsync(new CommandDefinition(
            setSlot, new { slot = targetSlot, pkid }, tx, cancellationToken: ct));
        rows += await conn.ExecuteAsync(new CommandDefinition(
            setSlot, new { slot = sourceSlot, pkid = occupantPkid.Value }, tx, cancellationToken: ct));

        tx.Commit();
        return rows;
    }

    public async Task<int> DeleteAsync(int pkid, CancellationToken ct = default)
    {
        using var conn = await _factory.CreateOpenConnectionAsync(ct);
        // Nothing references FeaturedPromoItem, so this never raises SQL 547 — unlike
        // Course/Partner/CourseGroup, the controller has no 409 branch to catch.
        return await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM FeaturedPromoItem WHERE pkid = @pkid", new { pkid }, cancellationToken: ct));
    }
}
