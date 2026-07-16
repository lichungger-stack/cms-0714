namespace CMS.API.Models;

/// <summary>
/// Response model for a FeaturedPromoItem (首頁上稿) — one promo pinned to a
/// (ScheduleOn, TrainingCenter, Slot) cell of the weekly board.
/// <see cref="Pkid"/> is an int IDENTITY PK. The two FK columns are returned both as raw pkids
/// (for the form) and as JOINed display labels (for the board).
/// </summary>
public class FeaturedPromoItem
{
    public int Pkid { get; set; }

    public DateOnly ScheduleOn { get; set; }

    public short TrainingCenterPkid { get; set; }

    /// <summary>JOINed from TrainingCenter.Name (中心) — the board's tab label.</summary>
    public string TrainingCenterName { get; set; } = "";

    /// <summary>1..3 — unique per (ScheduleOn, TrainingCenter_pkid).</summary>
    public byte Slot { get; set; }

    public int PromotionPkid { get; set; }

    /// <summary>JOINed from Promotion2.PromoCode — what the board shows in place of the pkid.</summary>
    public string PromoCode { get; set; } = "";

    public string Topic { get; set; } = "";
    public string Description { get; set; } = "";
}
