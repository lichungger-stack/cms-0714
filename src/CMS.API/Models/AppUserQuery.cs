namespace CMS.API.Models;

/// <summary>Search DTO for the AppUser list filter drawer.</summary>
public class AppUserQuery
{
    /// <summary>LIKE match across UserId and UserName.</summary>
    public string? Keyword { get; set; }

    /// <summary>Tri-state exact-match filter on IsActive (null = no filter).</summary>
    public bool? IsActive { get; set; }
}
