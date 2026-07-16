namespace CMS.API.Models;

/// <summary>Search DTO for the Partner list filter drawer.</summary>
public class PartnerQuery
{
    /// <summary>LIKE match on Name, AppKey, NameOnPartnerMenu, NameOnCourseDetailPage.</summary>
    public string? Keyword { get; set; }
}
