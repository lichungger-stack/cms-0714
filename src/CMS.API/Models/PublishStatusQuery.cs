namespace CMS.API.Models;

/// <summary>Search DTO for the PublishStatus list filter drawer.</summary>
public class PublishStatusQuery
{
    /// <summary>LIKE match on Description.</summary>
    public string? Keyword { get; set; }

    /// <summary>Tri-state exact-match filter on IsDraft (null = no filter).</summary>
    public bool? IsDraft { get; set; }

    /// <summary>Tri-state exact-match filter on IsPublished (null = no filter).</summary>
    public bool? IsPublished { get; set; }

    /// <summary>Tri-state exact-match filter on IsDiscontinued (null = no filter).</summary>
    public bool? IsDiscontinued { get; set; }
}
