using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>
/// Write DTO for creating/updating a Course. On create <see cref="Pkid"/> is ignored
/// (int IDENTITY, server-assigned); on update it is the immutable key.
/// </summary>
public class CourseRequest
{
    public int Pkid { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = "";

    [MaxLength(300)]
    public string? OfficialTitle { get; set; }

    [Required, MaxLength(50)]
    public string CourseId { get; set; } = "";

    [Required, MaxLength(50)]
    public string ProdCourseId { get; set; } = "";

    [Required, MaxLength(100)]
    public string FriendlyUrl { get; set; } = "";

    public int DisplayOrder { get; set; }

    public short PartnerPkid { get; set; }

    /// <summary>Nullable FK — null means 未指定課程群組.</summary>
    public short? CourseGroupPkid { get; set; }

    public byte PublishStatusPkid { get; set; }

    public DateOnly ScheduleOn { get; set; }
    public DateOnly ScheduleOff { get; set; }

    public short Hour { get; set; }

    /// <summary>decimal(9,0) — whole currency units.</summary>
    public decimal ListPrice { get; set; }

    /// <summary>decimal(9,1) — one decimal place.</summary>
    public decimal LearningCredit { get; set; }

    [MaxLength(500)]
    public string? Material { get; set; }

    [MaxLength(4000)]
    public string? Objective { get; set; }

    [MaxLength(500)]
    public string? Target { get; set; }

    [MaxLength(4000)]
    public string? Prerequisites { get; set; }

    /// <summary>nvarchar(max) — no length cap.</summary>
    public string? Outline { get; set; }

    /// <summary>nvarchar(max) — no length cap.</summary>
    public string? TowardCertOrExam { get; set; }

    [MaxLength(4000)]
    public string? Note { get; set; }

    [MaxLength(4000)]
    public string? OtherInfo { get; set; }

    public bool CanRepeat { get; set; }

    /// <summary>N-N: CourseInCertification rows to sync.</summary>
    public List<int> CertificationPkids { get; set; } = [];

    /// <summary>N-N: CourseJobCategories rows to sync.</summary>
    public List<short> JobCategoryPkids { get; set; } = [];
}
