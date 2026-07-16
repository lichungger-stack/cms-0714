using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IFeaturedPromoItemRepository
{
    Task<IEnumerable<FeaturedPromoItem>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// Board query. <see cref="FeaturedPromoItemQuery.WeekStart"/> must already be a Monday —
    /// the controller snaps it — and filters ScheduleOn over that Monday..Sunday window.
    /// </summary>
    Task<IEnumerable<FeaturedPromoItem>> QueryAsync(FeaturedPromoItemQuery query, CancellationToken ct = default);

    Task<FeaturedPromoItem?> GetByIdAsync(int pkid, CancellationToken ct = default);

    Task<bool> ExistsAsync(int pkid, CancellationToken ct = default);

    /// <summary>
    /// True when (ScheduleOn, TrainingCenter_pkid, Slot) is already taken — the UNIQUE
    /// constraint IX_FeaturedPromoItem_UniqueDateLocSlot. <paramref name="excludePkid"/> lets an
    /// update ignore the row being edited.
    /// </summary>
    Task<bool> SlotTakenAsync(
        DateOnly scheduleOn, short trainingCenterPkid, byte slot, int? excludePkid = null,
        CancellationToken ct = default);

    /// <summary>Inserts the item (pkid is an int IDENTITY). Returns the new pkid.</summary>
    Task<int> CreateAsync(FeaturedPromoItemRequest request, CancellationToken ct = default);

    /// <summary>Updates the item (keyed by pkid — pkid is immutable). Returns rows affected.</summary>
    Task<int> UpdateAsync(FeaturedPromoItemRequest request, CancellationToken ct = default);

    /// <summary>
    /// Moves the item to <paramref name="targetSlot"/> within its own (ScheduleOn, TrainingCenter)
    /// day, swapping with the occupant of that slot when there is one. Returns rows affected.
    /// </summary>
    Task<int> MoveToSlotAsync(int pkid, byte targetSlot, CancellationToken ct = default);

    /// <summary>Deletes the item. Returns rows affected.</summary>
    Task<int> DeleteAsync(int pkid, CancellationToken ct = default);
}
