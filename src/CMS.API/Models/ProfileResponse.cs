namespace CMS.API.Models;

/// <summary>
/// The result of <c>PUT /api/Auth/profile</c>: the caller's own identity, with <c>UserName</c> as
/// it was actually stored (trimmed).
/// <para>
/// No <c>AccessToken</c>. The token issued at login carries a <c>userName</c> claim that goes stale
/// the moment the name changes, but nothing reads it — the client shows the name from its stored
/// profile, and only roles are decoded out of the token. Re-minting a token here would put a
/// non-credential endpoint on the token-issuing path and silently restart the 24-hour window on
/// every save.
/// </para>
/// </summary>
public class ProfileResponse
{
    public string UserId { get; set; } = "";
    public string UserName { get; set; } = "";
}
