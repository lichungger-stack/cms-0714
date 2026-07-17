namespace CMS.API.Models;

/// <summary>
/// Response model for a Course (課程) — the master record for a training course.
/// <see cref="Pkid"/> is an int IDENTITY PK. The three FK columns are returned both as raw
/// pkids (for the form dropdowns) and as JOINed display labels (for the list/detail pages).
/// </summary>
public class Course
{
    public int Pkid { get; set; }
    public string Title { get; set; } = "";
    public string? OfficialTitle { get; set; }
    public string CourseId { get; set; } = "";
    public string ProdCourseId { get; set; } = "";
    public string FriendlyUrl { get; set; } = "";
    public int DisplayOrder { get; set; }

    public short PartnerPkid { get; set; }

    /// <summary>JOINed from Partner.Name (原廠).</summary>
    public string PartnerName { get; set; } = "";

    public short? CourseGroupPkid { get; set; }

    /// <summary>LEFT JOINed from CourseGroup.Description (課程群組) — null when unassigned.</summary>
    public string? CourseGroupDescription { get; set; }

    public byte PublishStatusPkid { get; set; }

    /// <summary>JOINed from PublishStatus.Description (上架狀態).</summary>
    public string PublishStatusDescription { get; set; } = "";

    /// <summary>
    /// JOINed from PublishStatus.IsPublished — whether the course is live on the public site.
    /// Drives the PDF export's QR (the public Course/Show page 404s for an unpublished course).
    /// </summary>
    public bool IsPublished { get; set; }

    public DateOnly ScheduleOn { get; set; }
    public DateOnly ScheduleOff { get; set; }
    public short Hour { get; set; }
    public decimal ListPrice { get; set; }
    public decimal LearningCredit { get; set; }

    public string? Material { get; set; }
    public string? Objective { get; set; }
    public string? Target { get; set; }
    public string? Prerequisites { get; set; }
    public string? Outline { get; set; }
    public string? TowardCertOrExam { get; set; }
    public string? Note { get; set; }
    public string? OtherInfo { get; set; }
    public bool CanRepeat { get; set; }

    /// <summary>Assigned Certification pkids — populated on GET by pkid only (N+1 on list).</summary>
    public List<int> CertificationPkids { get; set; } = [];

    /// <summary>Assigned JobCategory pkids — populated on GET by pkid only (N+1 on list).</summary>
    public List<short> JobCategoryPkids { get; set; } = [];
}
