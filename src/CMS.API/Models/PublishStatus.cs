namespace CMS.API.Models;

/// <summary>
/// Response model for the PublishStatus lookup table. Unlike other entities,
/// <see cref="Pkid"/> is a user-supplied <c>tinyint</c> primary key (NOT an IDENTITY column).
/// </summary>
public class PublishStatus
{
    public byte Pkid { get; set; }
    public string Description { get; set; } = "";
    public bool IsDraft { get; set; }
    public bool IsPublished { get; set; }
    public bool IsDiscontinued { get; set; }
}
