namespace CMS.API.Models;

/// <summary>
/// Response model for the AppRole table. The true primary key is the string
/// <see cref="RoleId"/>; <see cref="Pkid"/> is an IDENTITY column used for display only.
/// </summary>
public class AppRole
{
    public int Pkid { get; set; }
    public string RoleId { get; set; } = "";
    public string RoleName { get; set; } = "";
    public int PermissionLevel { get; set; }
    public string? Description { get; set; }

    /// <summary>Count of users assigned to this role (subquery over AppUserRole).</summary>
    public int UserCount { get; set; }

    /// <summary>Assigned user ids (N-N via AppUserRole). Populated only on GET by id.</summary>
    public List<string> UserIds { get; set; } = [];
}
