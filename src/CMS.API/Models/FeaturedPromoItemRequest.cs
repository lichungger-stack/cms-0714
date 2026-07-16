using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>
/// Write DTO for creating/updating a FeaturedPromoItem. On create <see cref="Pkid"/> is ignored
/// (int IDENTITY, server-assigned); on update it is the immutable key.
/// (ScheduleOn, TrainingCenterPkid, Slot) is a UNIQUE constraint — the controller checks it and
/// returns 409 rather than letting the insert raise SQL 2627.
/// </summary>
public class FeaturedPromoItemRequest
{
    public int Pkid { get; set; }

    public DateOnly ScheduleOn { get; set; }

    public short TrainingCenterPkid { get; set; }

    /// <summary>1..3 — validated by the controller.</summary>
    public byte Slot { get; set; }

    public int PromotionPkid { get; set; }

    [Required, MaxLength(100)]
    public string Topic { get; set; } = "";

    [Required, MaxLength(300)]
    public string Description { get; set; } = "";
}
