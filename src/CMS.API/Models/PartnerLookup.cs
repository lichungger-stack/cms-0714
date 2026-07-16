namespace CMS.API.Models;

/// <summary>
/// Slim lookup row for Partner, used to populate partner dropdowns on the
/// Course / Certification / PartnerCourseGroup forms.
/// </summary>
public class PartnerLookup
{
    public short Pkid { get; set; }
    public string Name { get; set; } = "";
}
