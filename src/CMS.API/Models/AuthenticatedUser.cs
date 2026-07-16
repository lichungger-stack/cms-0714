namespace CMS.API.Models;

/// <summary>
/// A user whose credentials have already been verified — the result of
/// <see cref="Repositories.IAuthRepository.ValidateCredentialsAsync"/>, and the input to the
/// JWT claims.
/// <para>
/// There is deliberately no <c>PasswordHash</c> here. The hash is compared inside the
/// repository's SQL and is never selected, so it has no route into a token or a response.
/// </para>
/// </summary>
public class AuthenticatedUser
{
    public string UserId { get; set; } = "";
    public string UserName { get; set; } = "";

    /// <summary>Every RoleId assigned to this user (N-N via AppUserRole). One role claim each.</summary>
    public List<string> RoleIds { get; set; } = [];
}
