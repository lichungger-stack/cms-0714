namespace CMS.API.Models;

/// <summary>
/// Write DTO for creating/updating an AppRole. The row is keyed by <see cref="RoleId"/>
/// (immutable in edit mode). <see cref="UserIds"/> carries the N-N AppUserRole set.
/// </summary>
public class AppRoleRequest
{
    public string RoleId { get; set; } = "";
    public string RoleName { get; set; } = "";
    public int PermissionLevel { get; set; } = 100;
    public string? Description { get; set; }
    public List<string> UserIds { get; set; } = [];
}
