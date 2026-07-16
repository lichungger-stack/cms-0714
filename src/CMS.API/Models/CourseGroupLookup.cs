namespace CMS.API.Models;

/// <summary>
/// Slim lookup row for CourseGroup, used to populate course-group dropdowns on the
/// Course (and PartnerCourseGroup) forms.
/// </summary>
public class CourseGroupLookup
{
    public short Pkid { get; set; }
    public string Description { get; set; } = "";
}
