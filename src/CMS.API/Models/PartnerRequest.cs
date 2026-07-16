using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>
/// Write DTO for creating/updating a Partner. On create <see cref="Pkid"/> is ignored
/// (smallint IDENTITY, server-assigned); on update it is the immutable key.
/// </summary>
public class PartnerRequest
{
    public short Pkid { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = "";

    [Required, MaxLength(10)]
    public string AppKey { get; set; } = "";

    [Required, MaxLength(200)]
    public string NameOnPartnerMenu { get; set; } = "";

    [Required, MaxLength(50)]
    public string NameOnCourseDetailPage { get; set; } = "";

    public int DisplayOrder { get; set; }

    [MaxLength(50)]
    public string? ImageFilename { get; set; }
}
