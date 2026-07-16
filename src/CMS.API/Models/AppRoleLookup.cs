namespace CMS.API.Models;

/// <summary>Slim lookup row for AppRole, used to populate the user's role multiselect.</summary>
public class AppRoleLookup
{
    public string RoleId { get; set; } = "";
    public string RoleName { get; set; } = "";

    /// <summary>Display label: "RoleName (RoleId)".</summary>
    public string Label => $"{RoleName} ({RoleId})";
}
