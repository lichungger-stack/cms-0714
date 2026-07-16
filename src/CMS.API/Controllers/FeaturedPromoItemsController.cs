using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/featured-promo-items")]
public class FeaturedPromoItemsController : ControllerBase
{
    /// <summary>The board renders exactly three slots per day (see the UI spec).</summary>
    internal const byte MinSlot = 1;
    internal const byte MaxSlot = 3;

    private readonly IFeaturedPromoItemRepository _repo;

    public FeaturedPromoItemsController(IFeaturedPromoItemRepository repo) => _repo = repo;

    /// <summary>All featured promo items (ordered by date, centre, slot).</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<FeaturedPromoItem>>> GetAll(CancellationToken ct)
        => Ok(await _repo.GetAllAsync(ct));

    /// <summary>
    /// Board query — one TrainingCenter tab, one Monday–Sunday week. WeekStart is snapped back to
    /// its own week's Monday here, so the window is well-defined whichever day the client sends.
    /// </summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<FeaturedPromoItem>>> Query(
        [FromBody] FeaturedPromoItemQuery query, CancellationToken ct)
    {
        if (query.WeekStart.HasValue)
            query.WeekStart = WeekRange.StartOfWeek(query.WeekStart.Value);

        return Ok(await _repo.QueryAsync(query, ct));
    }

    /// <summary>Single item by pkid (int IDENTITY PK).</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<FeaturedPromoItem>> GetById(int id, CancellationToken ct)
    {
        var item = await _repo.GetByIdAsync(id, ct);
        return item is null ? NotFound() : Ok(item);
    }

    /// <summary>
    /// Create an item. 400 if a required field is missing or Slot is out of range;
    /// 409 if that (date, centre, slot) cell is already filled. pkid is server-assigned.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<FeaturedPromoItem>> Create(
        [FromBody] FeaturedPromoItemRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } bad) return bad;

        if (await _repo.SlotTakenAsync(request.ScheduleOn, request.TrainingCenterPkid, request.Slot, null, ct))
            return Conflict(SlotTakenMessage(request));

        var pkid = await _repo.CreateAsync(request, ct);
        var created = await _repo.GetByIdAsync(pkid, ct);
        return CreatedAtAction(nameof(GetById), new { id = pkid }, created);
    }

    /// <summary>
    /// Update an item (keyed by pkid in the body — pkid is immutable). 409 if the edit would move
    /// the row onto a (date, centre, slot) cell another row already holds.
    /// </summary>
    [HttpPut]
    public async Task<ActionResult<FeaturedPromoItem>> Update(
        [FromBody] FeaturedPromoItemRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } bad) return bad;

        if (!await _repo.ExistsAsync(request.Pkid, ct))
            return NotFound();

        // Excludes the row being edited, so re-saving it unmoved is not a self-conflict.
        if (await _repo.SlotTakenAsync(
                request.ScheduleOn, request.TrainingCenterPkid, request.Slot, request.Pkid, ct))
            return Conflict(SlotTakenMessage(request));

        await _repo.UpdateAsync(request, ct);
        return Ok(await _repo.GetByIdAsync(request.Pkid, ct));
    }

    /// <summary>Move the item one slot down (1 → 2), swapping with whatever holds the target slot.</summary>
    [HttpPost("{id}/move-down")]
    public Task<IActionResult> MoveDown(int id, CancellationToken ct) => MoveAsync(id, +1, ct);

    /// <summary>Move the item one slot up (2 → 1), swapping with whatever holds the target slot.</summary>
    [HttpPost("{id}/move-up")]
    public Task<IActionResult> MoveUp(int id, CancellationToken ct) => MoveAsync(id, -1, ct);

    /// <summary>Delete the item. Nothing references FeaturedPromoItem, so there is no FK-547 409 path.</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var rows = await _repo.DeleteAsync(id, ct);
        return rows == 0 ? NotFound() : NoContent();
    }

    // Shared by move-up / move-down: the target slot is read off the current row, so a move past
    // either end of the 1..3 range is a 400 rather than a silent no-op.
    private async Task<IActionResult> MoveAsync(int id, int delta, CancellationToken ct)
    {
        var item = await _repo.GetByIdAsync(id, ct);
        if (item is null) return NotFound();

        var target = item.Slot + delta;
        if (target < MinSlot || target > MaxSlot)
            return BadRequest($"順序 (Slot) must stay within {MinSlot}–{MaxSlot}.");

        await _repo.MoveToSlotAsync(id, (byte)target, ct);
        return NoContent();
    }

    // Required-field validation shared by Create/Update. ScheduleOn and the FK pkids are
    // non-nullable value types, so model binding already guarantees a value — only the NOT NULL
    // strings and the slot range need checking here.
    private BadRequestObjectResult? Validate(FeaturedPromoItemRequest request)
    {
        if (request.Slot < MinSlot || request.Slot > MaxSlot)
            return BadRequest($"順序 (Slot) must be between {MinSlot} and {MaxSlot}.");
        if (request.PromotionPkid <= 0)
            return BadRequest("活動代碼 (PromoCode) is required.");
        if (string.IsNullOrWhiteSpace(request.Topic))
            return BadRequest("主題 (Topic) is required.");
        if (string.IsNullOrWhiteSpace(request.Description))
            return BadRequest("說明 (Description) is required.");
        return null;
    }

    private static string SlotTakenMessage(FeaturedPromoItemRequest request)
        => $"排程日 {request.ScheduleOn:yyyy-MM-dd} 的中心 {request.TrainingCenterPkid} 順序 {request.Slot} 已有資料。";
}
