namespace CMS.API.Models;

/// <summary>
/// The user profile returned by a successful login. These three properties are the whole
/// contract — <c>PasswordHash</c> is absent here by design, and there is no path for it to
/// reach this type (see <see cref="AuthenticatedUser"/>).
/// </summary>
public class LoginResponse
{
    public string UserId { get; set; } = "";
    public string UserName { get; set; } = "";

    /// <summary>The signed JWT access token.</summary>
    public string AccessToken { get; set; } = "";
}
