namespace CMS.API.Models;

/// <summary>
/// Slim lookup row for PublishStatus, used to populate publish-status dropdowns
/// on the Course and Promotion forms.
/// </summary>
public class PublishStatusLookup
{
    public byte Pkid { get; set; }
    public string Description { get; set; } = "";
}
