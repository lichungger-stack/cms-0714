namespace CMS.API.Models;

/// <summary>
/// Slim lookup row for Certification, used to populate the Course certification multiselect.
/// Certification.Title is nchar(100) NULL — the repository RTRIMs and coalesces it.
/// </summary>
public class CertificationLookup
{
    public int Pkid { get; set; }
    public string Title { get; set; } = "";

    /// <summary>Owning partner's name — Title alone is ambiguous across partners.</summary>
    public string PartnerName { get; set; } = "";

    /// <summary>Display label: "PartnerName — Title".</summary>
    public string Label => $"{PartnerName} — {Title}";
}
