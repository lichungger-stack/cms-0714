namespace CMS.API.Models;

/// <summary>
/// Search DTO for the FeaturedPromoItem weekly board. Every field is optional; a null value
/// contributes no WHERE clause, and the supplied filters are AND-ed together.
/// </summary>
public class FeaturedPromoItemQuery
{
    /// <summary>The board's active tab — filters TrainingCenter_pkid.</summary>
    public short? TrainingCenterPkid { get; set; }

    /// <summary>
    /// Any date inside the wanted week. The controller snaps it back to that week's Monday, so
    /// the repository always filters ScheduleOn over a Monday–Sunday window.
    /// </summary>
    public DateOnly? WeekStart { get; set; }
}
