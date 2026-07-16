namespace CMS.API.Models;

/// <summary>Slim lookup row for JobCategory, used to populate the Course job-category multiselect.</summary>
public class JobCategoryLookup
{
    public short Pkid { get; set; }
    public string Description { get; set; } = "";
}
