using System.Security.Claims;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

/// <summary>
/// The API's one anonymous endpoint lives here — <see cref="Login"/>, which every other endpoint
/// depends on, since the fallback policy in <c>Program.cs</c> answers 401 without a Bearer token
/// and there would otherwise be no way to obtain one.
/// <para>
/// <c>[AllowAnonymous]</c> sits on <see cref="Login"/> alone and must stay there — <b>not</b> on
/// the class. AllowAnonymous anywhere in an endpoint's metadata wins outright: the authorization
/// middleware short-circuits on the first <c>IAllowAnonymous</c> it finds and never evaluates the
/// policy, so a class-level attribute would silently make <see cref="UpdateProfile"/> public
/// despite its own <c>[Authorize]</c>. Attribute precedence does not apply — the action-level
/// <c>[Authorize]</c> would simply be ignored, with no error to notice.
/// <c>AuthorizationTests.Profile_requires_a_token</c> is what fails if anyone moves it back up.
/// </para>
/// </summary>
[ApiController]
[Route("api/Auth")]
public class AuthController : ControllerBase
{
    /// <summary>
    /// The only failure message <see cref="Login"/> ever returns. Unknown user, wrong password and
    /// deactivated account must be indistinguishable to the caller, or the endpoint becomes an
    /// oracle for probing which user ids exist.
    /// <para>
    /// This reticence is specific to login. <see cref="UpdateProfile"/> is free to say what was
    /// wrong with a request — its caller is already authenticated and asking about themselves, so a
    /// precise 400 tells them nothing they don't know.
    /// </para>
    /// </summary>
    private const string InvalidCredentialsMessage = "Invalid credentials.";

    /// <summary>
    /// <see cref="ChangePassword"/>'s rejection when the stored hash does not match the supplied
    /// current password. Bilingual and specific, like <see cref="PasswordPolicy.ViolationMessage"/>
    /// and unlike <see cref="InvalidCredentialsMessage"/> — the caller is already authenticated and
    /// asking about their own account, so there is no user-enumeration oracle to protect here.
    /// <para>
    /// It names the overwhelmingly likely cause. The repository also answers "no match" for a user
    /// deleted or deactivated since their token was issued, and this message is then misleading —
    /// accepted deliberately: both are vanishingly rare, both leave the caller unable to proceed
    /// either way, and inventing separate messages for them would mean asking the database which
    /// one it was, purely to word a dead end more precisely.
    /// </para>
    /// </summary>
    private const string CurrentPasswordIncorrectMessage =
        "目前密碼不正確\n(Current password is incorrect.)";

    /// <summary><see cref="ChangePassword"/>'s rejection when the two new-password boxes disagree.</summary>
    private const string PasswordMismatchMessage =
        "新密碼與確認新密碼不一致\n(New password and confirmation do not match.)";

    private readonly IAuthRepository _repo;
    private readonly JwtTokenFactory _tokens;

    public AuthController(IAuthRepository repo, JwtTokenFactory tokens)
    {
        _repo = repo;
        _tokens = tokens;
    }

    /// <summary>Exchanges credentials for a 24-hour JWT and the user's profile.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        // Blank input is a failed credential check like any other — 401, not 400, so that a
        // probe learns nothing from the difference.
        if (string.IsNullOrWhiteSpace(request.UserId) || string.IsNullOrWhiteSpace(request.Password))
            return Unauthorized(InvalidCredentialsMessage);

        var user = await _repo.ValidateCredentialsAsync(request.UserId, request.Password, ct);
        if (user is null)
            return Unauthorized(InvalidCredentialsMessage);

        var signingKey = await _repo.GetSigningKeyAsync(ct);

        return Ok(new LoginResponse
        {
            UserId = user.UserId,
            UserName = user.UserName,
            AccessToken = _tokens.Create(user, signingKey),
        });
    }

    /// <summary>
    /// Renames the signed-in user. The row updated is the one named by the caller's own token —
    /// there is no way to address anybody else's.
    /// </summary>
    /// <remarks>
    /// The identity comes from the validated JWT and nowhere else.
    /// <see cref="UpdateProfileRequest"/> carries no UserId to be tempted by, so a body like
    /// <c>{ "userId": "someone-else", "userName": "x" }</c> deserializes with the extra property
    /// discarded and renames the caller — which is what
    /// <c>AuthorizationTests.Profile_ignores_a_userid_in_the_request_body</c> pins down.
    /// </remarks>
    [HttpPut("profile")]
    [Authorize]
    [ProducesResponseType(typeof(ProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProfileResponse>> UpdateProfile(
        [FromBody] UpdateProfileRequest request, CancellationToken ct)
    {
        // The token is already validated by the time we get here; this only guards against a
        // token that validated but carries no userId claim (not one this API mints).
        var userId = User.FindFirstValue(JwtTokenFactory.UserIdClaimType);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        var userName = request.UserName?.Trim() ?? "";
        if (userName.Length == 0)
            return BadRequest("UserName is required.");

        // Unlike login, a 404 here leaks nothing: the caller is asking about themselves, and only
        // a user deleted since their token was issued can reach it.
        if (!await _repo.UpdateUserNameAsync(userId, userName, ct))
            return NotFound();

        return Ok(new ProfileResponse { UserId = userId, UserName = userName });
    }

    /// <summary>
    /// Changes the signed-in user's own password. Like <see cref="UpdateProfile"/>, the row it acts
    /// on is named by the caller's token and there is no way to address anybody else's.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A wrong current password is 400, not 401 — and that is not a style choice.</b> Angular's
    /// <c>unauthorizedInterceptor</c> treats any 401 outside the login call as an expired session:
    /// it clears session storage and bounces to <c>/login</c>. A 401 here would therefore sign the
    /// user out for mistyping a password box — losing the form, the message, and the session, on
    /// the one page where the user is provably still authenticated. The token *did* authenticate;
    /// it is the body that was wrong, which is exactly what 400 means.
    /// </para>
    /// <para>
    /// The three checks run in the order the feature specifies — current password, then complexity,
    /// then confirmation — so the first thing a caller is told is the thing actually blocking them.
    /// Nothing is written until all three pass, and the write re-checks the current password inside
    /// its own WHERE clause (see <c>AuthRepository.ChangePasswordAsync</c>).
    /// </para>
    /// <para>
    /// No new token is issued and the existing one keeps working, matching
    /// <see cref="UpdateProfile"/>'s reasoning: nothing in the token depends on the password, and
    /// re-minting here would restart the 24-hour window on a password change. Note the corollary —
    /// a token stolen before the change survives it. Revoking that would need server-side token
    /// state (a per-user "not valid before" stamp checked on validation, which
    /// <c>PasswordUpdatedTime</c> could feed), which this API does not have; a stateless JWT cannot
    /// be recalled.
    /// </para>
    /// </remarks>
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        // Same guard as UpdateProfile: a token that validated but carries no userId claim is not
        // one this API mints, and with no identity there is no row whose password to change.
        var userId = User.FindFirstValue(JwtTokenFactory.UserIdClaimType);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        var currentPassword = request.CurrentPassword ?? "";
        var newPassword = request.NewPassword ?? "";

        // 1. Prove the caller knows the password they are replacing. A stolen or borrowed token
        //    reaches this line; it does not get past it. Nothing below has run, so a failure here
        //    leaves the row exactly as it was.
        if (!await _repo.VerifyPasswordAsync(userId, currentPassword, ct))
            return BadRequest(CurrentPasswordIncorrectMessage);

        // 2. The new password must be strong enough. Checked here and not only in the browser:
        //    the form's copy of this rule is a convenience, and nothing obliges a caller to use it.
        if (!PasswordPolicy.IsCompliant(newPassword))
            return BadRequest(PasswordPolicy.ViolationMessage);

        // 3. ...and the caller must know what they just typed. Ordinal, not culture-aware: two
        //    passwords that a culture-sensitive comparison calls equal still hash differently, so
        //    accepting them would let a user confirm a password they cannot log in with.
        if (!string.Equals(newPassword, request.ConfirmNewPassword, StringComparison.Ordinal))
            return BadRequest(PasswordMismatchMessage);

        // 4. Write. The current password rides along into the WHERE clause so the verification in
        //    step 1 and this UPDATE are one atomic statement — false here means the row changed
        //    underneath us (or vanished) between the two, not that a check was skipped.
        if (!await _repo.ChangePasswordAsync(userId, currentPassword, newPassword, ct))
            return BadRequest(CurrentPasswordIncorrectMessage);

        // 204: there is nothing to say, and nothing that could be said without touching password
        // material. The client keeps its session — the token is unaffected by the change.
        return NoContent();
    }
}
