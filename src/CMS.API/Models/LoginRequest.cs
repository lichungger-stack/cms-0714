namespace CMS.API.Models;

/// <summary>Credentials posted to <c>POST /api/Auth/login</c>.</summary>
public class LoginRequest
{
    public string UserId { get; set; } = "";
    public string Password { get; set; } = "";
}
