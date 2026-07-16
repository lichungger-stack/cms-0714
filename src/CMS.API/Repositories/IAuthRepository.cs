using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IAuthRepository
{
    /// <summary>
    /// Verifies userId + password against AppUser (UserId match, IsActive = 1, PasswordHash =
    /// SHA-256 of the password) and returns the user with its role ids, or <c>null</c> if any
    /// check fails.
    /// <para>
    /// The three failure causes are deliberately collapsed into one <c>null</c>: the caller
    /// cannot tell an unknown user from a wrong password from a deactivated account, which is
    /// what lets the endpoint return a single generic 401 without leaking which part failed.
    /// </para>
    /// </summary>
    Task<AuthenticatedUser?> ValidateCredentialsAsync(string userId, string password, CancellationToken ct = default);

    /// <summary>
    /// True when <paramref name="password"/> is the current password of an active
    /// <paramref name="userId"/> — the same predicate <see cref="ValidateCredentialsAsync"/> uses,
    /// with the hash compared inside SQL and never selected.
    /// <para>
    /// The causes of a <c>false</c> are collapsed exactly as they are for login (wrong password /
    /// no such row / deactivated), but for a different reason: not secrecy — the caller is asking
    /// about their own account and learns nothing — simply that one statement answers all three,
    /// and there is nothing a caller could do differently if told which.
    /// </para>
    /// </summary>
    Task<bool> VerifyPasswordAsync(string userId, string password, CancellationToken ct = default);

    /// <summary>
    /// Sets the user's <c>PasswordHash</c> to the SHA-256 of <paramref name="newPassword"/> and
    /// <c>PasswordUpdatedTime</c> to now, but <b>only</b> for a row whose stored hash still matches
    /// <paramref name="currentPassword"/>. Returns <c>false</c> if none does, having changed nothing.
    /// <para>
    /// <paramref name="currentPassword"/> is required here even though the caller has already
    /// verified it through <see cref="VerifyPasswordAsync"/>. That is the point: carrying it into
    /// the WHERE clause makes the check and the write a single atomic statement, so a password
    /// changed in the gap between the two cannot be silently overwritten by this one.
    /// </para>
    /// <para>
    /// <paramref name="userId"/> comes from the caller's validated JWT, never from a request body —
    /// the same rule as <see cref="UpdateUserNameAsync"/>, and load-bearing for the same reason.
    /// Both passwords arrive as plaintext and are hashed here; no hash crosses the wire in either
    /// direction.
    /// </para>
    /// </summary>
    Task<bool> ChangePasswordAsync(
        string userId, string currentPassword, string newPassword, CancellationToken ct = default);

    /// <summary>
    /// The JWT signing secret — the <c>symmetricSecurityKey</c> property of the SysConfig
    /// 'appConfig' JSON blob, read at runtime. Throws if it is missing or blank.
    /// </summary>
    Task<string> GetSigningKeyAsync(CancellationToken ct = default);

    /// <summary>
    /// Renames one AppUser, and only ever <c>UserName</c>. Returns <c>false</c> if no row has
    /// that <paramref name="userId"/>.
    /// <para>
    /// <paramref name="userId"/> comes from the caller's validated JWT, never from a request body
    /// — it identifies the row to update, so accepting it from the client would let anyone rename
    /// anyone. Nothing else about the user is touched: roles live in AppUserRole and are not
    /// reachable from here, and <c>IsActive</c>/<c>PasswordHash</c> stay out of the SET clause.
    /// </para>
    /// </summary>
    Task<bool> UpdateUserNameAsync(string userId, string userName, CancellationToken ct = default);
}
