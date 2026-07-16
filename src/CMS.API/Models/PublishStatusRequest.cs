namespace CMS.API.Models;

/// <summary>
/// Write DTO for creating/updating a PublishStatus. The row is keyed by the user-supplied
/// <see cref="Pkid"/> (tinyint), which is immutable in edit mode.
/// </summary>
public class PublishStatusRequest
{
    public byte Pkid { get; set; }
    public string Description { get; set; } = "";
    public bool IsDraft { get; set; }
    public bool IsPublished { get; set; }
    public bool IsDiscontinued { get; set; }
}
