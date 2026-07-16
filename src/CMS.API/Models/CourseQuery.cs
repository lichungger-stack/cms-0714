namespace CMS.API.Models;

/// <summary>
/// Search DTO for the Course list filter drawer. Every field is optional; a null/blank value
/// contributes no WHERE clause, and the supplied filters are AND-ed together.
/// </summary>
public class CourseQuery
{
    /// <summary>LIKE across Title, OfficialTitle, CourseId, ProdCourseId, FriendlyUrl.</summary>
    public string? Keyword { get; set; }

    public short? PartnerPkid { get; set; }
    public short? CourseGroupPkid { get; set; }
    public byte? PublishStatusPkid { get; set; }

    public DateOnly? ScheduleOnFrom { get; set; }
    public DateOnly? ScheduleOnTo { get; set; }
    public DateOnly? ScheduleOffFrom { get; set; }
    public DateOnly? ScheduleOffTo { get; set; }

    /// <summary>Tri-state: null = no filter, true/false = exact match.</summary>
    public bool? CanRepeat { get; set; }
}
