namespace CMS.API.Models;

/// <summary>
/// Response model for the AppUser table. The true primary key is the string
/// <see cref="UserId"/>; <see cref="Pkid"/> is an IDENTITY column used for display only.
/// <para>
/// <c>PasswordHash</c> is intentionally absent — it is a backend-only column that never
/// leaves the server (see <see cref="Repositories.AppUserRepository"/>).
/// </para>
/// </summary>
public class AppUser
{
    public int Pkid { get; set; }
    public string UserId { get; set; } = "";
    public string UserName { get; set; } = "";
    public bool IsActive { get; set; }

    /// <summary>When the password was last set (server-managed). Read-only on the wire.</summary>
    public DateTime? PasswordUpdatedTime { get; set; }

    /// <summary>Count of roles assigned to this user (subquery over AppUserRole).</summary>
    public int RoleCount { get; set; }

    /// <summary>Assigned role ids (N-N via AppUserRole). Populated only on GET by id.</summary>
    public List<string> RoleIds { get; set; } = [];
}
