namespace CMS.API.Models;

/// <summary>
/// Write DTO for creating/updating an AppUser. The row is keyed by <see cref="UserId"/>
/// (immutable in edit mode). <see cref="RoleIds"/> carries the N-N AppUserRole set.
/// <para>
/// <c>PasswordHash</c> is deliberately not here — it is never accepted from the client.
/// On create the server derives it from the default password; it is otherwise changed only
/// via the reset-password endpoint.
/// </para>
/// </summary>
public class AppUserRequest
{
    public string UserId { get; set; } = "";
    public string UserName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public List<string> RoleIds { get; set; } = [];
}
