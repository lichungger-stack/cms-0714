namespace CMS.API.Models;

/// <summary>
/// The body of <c>PUT /api/Auth/profile</c> — a signed-in user renaming themselves.
/// <para>
/// <c>UserName</c> is deliberately the only property. There is no <c>UserId</c> here and there
/// must never be one: the row to update is taken from the caller's JWT, so a UserId on the wire
/// could only ever be an attempt to rename somebody else. Leaving it off the type means a hostile
/// body cannot express the attack at all — the JSON is simply ignored — rather than relying on
/// the controller to remember not to read it. Roles are absent for the same reason: this endpoint
/// is not a route to privilege escalation.
/// </para>
/// </summary>
public class UpdateProfileRequest
{
    public string UserName { get; set; } = "";
}
