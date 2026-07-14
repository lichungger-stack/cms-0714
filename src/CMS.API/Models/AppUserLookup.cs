namespace CMS.API.Models;

/// <summary>Slim lookup row for AppUser, used to populate the role's user multiselect.</summary>
public class AppUserLookup
{
    public string UserId { get; set; } = "";
    public string UserName { get; set; } = "";

    /// <summary>Display label: "UserName (UserId)".</summary>
    public string Label => $"{UserName} ({UserId})";
}
