namespace CMS.API.Models;

/// <summary>
/// The body of <c>POST /api/Auth/change-password</c> — a signed-in user changing their own password.
/// <para>
/// There is no <c>UserId</c> here and there must never be one, exactly as in
/// <see cref="UpdateProfileRequest"/>: the row to update comes from the caller's JWT, so a UserId
/// on the wire could only ever be an attempt to change somebody else's password. Leaving it off
/// the type means a hostile body cannot express the attack at all — the extra JSON is discarded by
/// the deserializer — rather than relying on the controller to remember not to read it.
/// </para>
/// <para>
/// These are plaintext passwords, and they only ever travel inbound. Nothing hashed enters or
/// leaves: hashing is <see cref="Infrastructure.PasswordHasher"/>'s job on this side of the wire,
/// and a hash computed by the client would simply *become* the password — whoever stole it could
/// replay it without ever knowing what the user typed. The response carries no body at all, so
/// there is no return path for password material either.
/// </para>
/// </summary>
public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = "";
    public string NewPassword { get; set; } = "";

    /// <summary>
    /// The re-typed new password. Checked server-side as well as in the form: the client's copy of
    /// the check is a courtesy to the user, not a guarantee to the server, and a mismatch reaching
    /// here means the caller does not know what they just set their password to.
    /// </summary>
    public string ConfirmNewPassword { get; set; } = "";
}
