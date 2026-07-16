namespace CMS.API.Models;

/// <summary>
/// Response model for a CourseGroup (課程群組) — a grouping a course can belong to.
/// <see cref="Pkid"/> is a smallint IDENTITY PK. The table has just this key and a
/// required <see cref="Description"/>.
/// </summary>
public class CourseGroup
{
    public short Pkid { get; set; }
    public string Description { get; set; } = "";
}
