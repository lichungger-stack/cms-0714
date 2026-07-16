namespace CMS.API.Models;

/// <summary>
/// Response model for a Partner (合作廠商) — a training-content partner whose courses and
/// certifications are offered on the site. <see cref="Pkid"/> is a smallint IDENTITY PK.
/// </summary>
public class Partner
{
    public short Pkid { get; set; }
    public string Name { get; set; } = "";
    public string AppKey { get; set; } = "";
    public string NameOnPartnerMenu { get; set; } = "";
    public string NameOnCourseDetailPage { get; set; } = "";
    public int DisplayOrder { get; set; }
    public string? ImageFilename { get; set; }
}
