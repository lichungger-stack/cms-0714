using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>
/// Write DTO for creating/updating a CourseGroup. On create <see cref="Pkid"/> is ignored
/// (smallint IDENTITY, server-assigned); on update it is the immutable key.
/// </summary>
public class CourseGroupRequest
{
    public short Pkid { get; set; }

    [Required, MaxLength(100)]
    public string Description { get; set; } = "";
}
