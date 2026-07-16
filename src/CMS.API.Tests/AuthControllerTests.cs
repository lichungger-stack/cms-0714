using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CMS.API.Controllers;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Unit tests for <see cref="AuthController"/>'s login endpoint against a mocked repository,
/// using a real <see cref="JwtTokenFactory"/> so the issued token is genuinely signed and can
/// be decoded and verified here.
/// <para>
/// Scope caveat: the credential rules themselves (UserId match, IsActive = 1, PasswordHash =
/// SHA-256) live in <see cref="AuthRepository"/>'s SQL, which no mocked-repo test can reach —
/// see the 401 tests below.
/// </para>
/// </summary>
public class AuthControllerTests
{
    private readonly Mock<IAuthRepository> _repo = new(MockBehavior.Strict);

    private AuthController CreateController() => new(_repo.Object, new JwtTokenFactory());

    /// <summary>
    /// A controller whose <c>User</c> is signed in as <paramref name="userId"/> — the state the
    /// bearer middleware leaves behind, which is where <c>PUT /profile</c> reads its identity from.
    /// </summary>
    private AuthController CreateControllerSignedInAs(string userId)
    {
        var identity = new ClaimsIdentity(
            [new Claim(JwtTokenFactory.UserIdClaimType, userId)], "TestBearer");

        var controller = CreateController();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) },
        };
        return controller;
    }

    /// <summary>A throwaway 33-byte test key — HS256 needs at least 32. Not a real secret.</summary>
    private const string TestSigningKey = "cms-test-signing-key-0123456789ab";

    private static AuthenticatedUser SampleUser() => new()
    {
        UserId = "helen",
        UserName = "Helen Wang",
        RoleIds = ["Admin", "Editor"],
    };

    private static LoginRequest Login(string userId = "helen", string password = "correct-horse")
        => new() { UserId = userId, Password = password };

    /// <summary>Sets up a repo that authenticates exactly one credential pair and nothing else.</summary>
    private void SetupValidLogin(AuthenticatedUser user, string password = "correct-horse")
    {
        _repo.Setup(r => r.ValidateCredentialsAsync(user.UserId, password, It.IsAny<CancellationToken>()))
             .ReturnsAsync(user);
        _repo.Setup(r => r.GetSigningKeyAsync(It.IsAny<CancellationToken>()))
             .ReturnsAsync(TestSigningKey);
    }

    private static JwtSecurityToken DecodeToken(string accessToken)
        => new JwtSecurityTokenHandler().ReadJwtToken(accessToken);

    private static LoginResponse AssertOkResponse(ActionResult<LoginResponse> result)
    {
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        return Assert.IsType<LoginResponse>(ok.Value);
    }

    // ---- SUCCESS ----

    [Fact]
    public async Task Login_returns_profile_and_token_for_valid_active_user()
    {
        var user = SampleUser();
        SetupValidLogin(user);

        var body = AssertOkResponse(await CreateController().Login(Login(), CancellationToken.None));

        Assert.Equal("helen", body.UserId);
        Assert.Equal("Helen Wang", body.UserName);
        Assert.False(string.IsNullOrWhiteSpace(body.AccessToken));
    }

    [Fact]
    public async Task Login_signs_the_token_with_the_key_from_sysconfig()
    {
        SetupValidLogin(SampleUser());

        var body = AssertOkResponse(await CreateController().Login(Login(), CancellationToken.None));

        // Validating against the key the repo supplied proves the secret is not hard-coded and
        // that the signature is real — a tampered or differently-signed token throws here.
        var handler = new JwtSecurityTokenHandler();
        handler.InboundClaimTypeMap.Clear();
        var parameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSigningKey)),
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
        };

        var principal = handler.ValidateToken(body.AccessToken, parameters, out _);

        Assert.Equal("helen", principal.FindFirst(JwtTokenFactory.UserIdClaimType)?.Value);
        _repo.Verify(r => r.GetSigningKeyAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Login_rejects_a_token_signed_with_a_different_key()
    {
        SetupValidLogin(SampleUser());

        var body = AssertOkResponse(await CreateController().Login(Login(), CancellationToken.None));

        var wrongKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("a-completely-different-key-000000"));
        var parameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = wrongKey,
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = false,
        };

        Assert.Throws<SecurityTokenSignatureKeyNotFoundException>(
            () => new JwtSecurityTokenHandler().ValidateToken(body.AccessToken, parameters, out _));
    }

    // ---- CLAIMS ----

    [Fact]
    public async Task Token_carries_every_role_id_as_a_role_claim()
    {
        SetupValidLogin(SampleUser());

        var body = AssertOkResponse(await CreateController().Login(Login(), CancellationToken.None));

        var roles = DecodeToken(body.AccessToken).Claims
            .Where(c => c.Type == JwtTokenFactory.RoleClaimType)
            .Select(c => c.Value)
            .ToList();

        Assert.Equal(["Admin", "Editor"], roles);
    }

    [Fact]
    public async Task Token_carries_userid_and_username_claims()
    {
        SetupValidLogin(SampleUser());

        var body = AssertOkResponse(await CreateController().Login(Login(), CancellationToken.None));
        var claims = DecodeToken(body.AccessToken).Claims.ToList();

        Assert.Equal("helen", claims.Single(c => c.Type == JwtTokenFactory.UserIdClaimType).Value);
        Assert.Equal("Helen Wang", claims.Single(c => c.Type == JwtTokenFactory.UserNameClaimType).Value);
    }

    [Fact]
    public async Task Token_for_a_user_with_no_roles_carries_no_role_claims()
    {
        var user = SampleUser();
        user.RoleIds = [];
        SetupValidLogin(user);

        var body = AssertOkResponse(await CreateController().Login(Login(), CancellationToken.None));

        Assert.DoesNotContain(DecodeToken(body.AccessToken).Claims, c => c.Type == JwtTokenFactory.RoleClaimType);
    }

    // ---- EXPIRY ----

    [Fact]
    public async Task Token_expires_about_24_hours_after_issue()
    {
        SetupValidLogin(SampleUser());
        var before = DateTime.UtcNow;

        var body = AssertOkResponse(await CreateController().Login(Login(), CancellationToken.None));

        var token = DecodeToken(body.AccessToken);
        var expected = before.AddHours(24);

        // JWT exp has one-second resolution, so allow a small window rather than an exact match.
        Assert.InRange(token.ValidTo, expected.AddSeconds(-30), expected.AddSeconds(30));
        Assert.True(token.ValidTo > DateTime.UtcNow.AddHours(23), "token should still be valid well into the 24h window");
    }

    // ---- 401 ----
    //
    // The controller cannot distinguish these three causes: each is simply "the repository found
    // no matching row". That indistinguishability is the security property under test — but it
    // also means these tests pin the *contract*, not the credential rules. The rules are SQL in
    // AuthRepository (IsActive = 1 and the hash comparison) and are unreachable from a mocked
    // repo; only a live-DB smoke test covers them.

    [Fact]
    public async Task Login_returns_401_for_wrong_password()
    {
        _repo.Setup(r => r.ValidateCredentialsAsync("helen", "wrong-password", It.IsAny<CancellationToken>()))
             .ReturnsAsync((AuthenticatedUser?)null);

        var result = await CreateController().Login(Login(password: "wrong-password"), CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }

    [Fact]
    public async Task Login_returns_401_for_unknown_userid()
    {
        _repo.Setup(r => r.ValidateCredentialsAsync("nobody", It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync((AuthenticatedUser?)null);

        var result = await CreateController().Login(Login(userId: "nobody"), CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }

    [Fact]
    public async Task Login_returns_401_for_inactive_user()
    {
        // An IsActive = 0 user fails the SQL predicate, so the repo yields null exactly as it
        // does for a bad password.
        _repo.Setup(r => r.ValidateCredentialsAsync("deactivated", It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync((AuthenticatedUser?)null);

        var result = await CreateController().Login(Login(userId: "deactivated"), CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }

    [Fact]
    public async Task Login_returns_401_for_blank_credentials_without_touching_the_repository()
    {
        // Strict mock: any repo call here fails the test.
        var result = await CreateController().Login(Login(userId: "", password: ""), CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
        _repo.Verify(r => r.ValidateCredentialsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task All_401_causes_return_the_same_generic_message()
    {
        _repo.Setup(r => r.ValidateCredentialsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync((AuthenticatedUser?)null);
        var controller = CreateController();

        var messages = new List<object?>();
        foreach (var attempt in new[] { Login("helen", "wrong"), Login("nobody", "x"), Login("deactivated", "x") })
        {
            var unauthorized = Assert.IsType<UnauthorizedObjectResult>(
                (await controller.Login(attempt, CancellationToken.None)).Result);
            messages.Add(unauthorized.Value);
        }

        // One distinct message across all causes — otherwise the response says which check failed.
        Assert.Single(messages.Distinct());
        Assert.DoesNotContain("password", messages[0]!.ToString()!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("active", messages[0]!.ToString()!, StringComparison.OrdinalIgnoreCase);
    }

    // ---- PasswordHash must never surface ----

    [Fact]
    public async Task Response_contains_only_userid_username_and_accesstoken()
    {
        SetupValidLogin(SampleUser());

        var body = AssertOkResponse(await CreateController().Login(Login(), CancellationToken.None));

        // Serialize the way the API actually would, then inspect the wire shape itself.
        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        });
        var properties = JsonDocument.Parse(json).RootElement
            .EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToList();

        Assert.Equal(["accessToken", "userId", "userName"], properties);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LoginResponse_has_no_password_property_at_all()
    {
        // Guards the contract at the type level: nobody can add a hash property without this failing.
        var propertyNames = typeof(LoginResponse).GetProperties().Select(p => p.Name).OrderBy(n => n).ToList();

        Assert.Equal(["AccessToken", "UserId", "UserName"], propertyNames);
    }

    // ---- PUT /profile: the JWT names the row, the body never does ----

    [Fact]
    public async Task UpdateProfile_updates_the_username_of_the_jwt_user()
    {
        _repo.Setup(r => r.UpdateUserNameAsync("helen", "Helen Chen", It.IsAny<CancellationToken>()))
             .ReturnsAsync(true);
        var controller = CreateControllerSignedInAs("helen");

        var result = await controller.UpdateProfile(
            new UpdateProfileRequest { UserName = "Helen Chen" }, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var body = Assert.IsType<ProfileResponse>(ok.Value);
        Assert.Equal("helen", body.UserId);
        Assert.Equal("Helen Chen", body.UserName);
        // Strict mock: this passing at all means no other userId was ever passed to the repo.
        _repo.Verify(r => r.UpdateUserNameAsync("helen", "Helen Chen", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateProfile_uses_the_claim_userid_even_when_another_user_is_signed_in()
    {
        // Same request body, different token: the row that moves follows the token, not the body.
        _repo.Setup(r => r.UpdateUserNameAsync("mallory", "Helen Chen", It.IsAny<CancellationToken>()))
             .ReturnsAsync(true);

        var result = await CreateControllerSignedInAs("mallory").UpdateProfile(
            new UpdateProfileRequest { UserName = "Helen Chen" }, CancellationToken.None);

        var body = Assert.IsType<ProfileResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal("mallory", body.UserId);
    }

    [Fact]
    public void UpdateProfileRequest_has_no_userid_or_role_property_at_all()
    {
        // The structural half of "a UserId in the body is ignored": there is nothing to bind it
        // to, so the attack cannot be expressed rather than being defended against per-request.
        // Adding either property back fails here, before it can reach the endpoint.
        var propertyNames = typeof(UpdateProfileRequest).GetProperties().Select(p => p.Name).ToList();

        Assert.Equal(["UserName"], propertyNames);
    }

    [Fact]
    public void ProfileResponse_never_carries_a_token_or_password_material()
    {
        var propertyNames = typeof(ProfileResponse).GetProperties().Select(p => p.Name).OrderBy(n => n).ToList();

        Assert.Equal(["UserId", "UserName"], propertyNames);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n ")]
    public async Task UpdateProfile_returns_400_for_a_blank_username_without_touching_the_repository(string userName)
    {
        // Strict mock: an UPDATE reaching the repo here fails the test, so a blank name can never
        // wipe the stored one.
        var controller = CreateControllerSignedInAs("helen");

        var result = await controller.UpdateProfile(
            new UpdateProfileRequest { UserName = userName }, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        _repo.Verify(
            r => r.UpdateUserNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task UpdateProfile_trims_the_username_before_storing_it()
    {
        _repo.Setup(r => r.UpdateUserNameAsync("helen", "Helen Chen", It.IsAny<CancellationToken>()))
             .ReturnsAsync(true);

        var result = await CreateControllerSignedInAs("helen").UpdateProfile(
            new UpdateProfileRequest { UserName = "  Helen Chen  " }, CancellationToken.None);

        // Trimmed on the way to the database *and* in the echo back, so the client stores exactly
        // what the row now holds.
        _repo.Verify(r => r.UpdateUserNameAsync("helen", "Helen Chen", It.IsAny<CancellationToken>()), Times.Once);
        var body = Assert.IsType<ProfileResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal("Helen Chen", body.UserName);
    }

    [Fact]
    public async Task UpdateProfile_returns_404_when_the_user_no_longer_exists()
    {
        // A valid token outliving its user: the token is good for 24h, the row can go at any time.
        _repo.Setup(r => r.UpdateUserNameAsync("ghost", It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync(false);

        var result = await CreateControllerSignedInAs("ghost").UpdateProfile(
            new UpdateProfileRequest { UserName = "Nobody" }, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task UpdateProfile_returns_401_when_the_token_carries_no_userid_claim()
    {
        // Not a token this API mints, but the endpoint must not fall back to anything from the
        // body when the claim is missing — with no identity there is no row to rename.
        var controller = CreateController();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) },
        };

        var result = await controller.UpdateProfile(
            new UpdateProfileRequest { UserName = "Helen Chen" }, CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result.Result);
        _repo.Verify(
            r => r.UpdateUserNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ---- POST /change-password ----
    //
    // Same scope caveat as login, and it bites in the same place: with the repository mocked, "the
    // current password is wrong" is just "VerifyPasswordAsync returned false". The real comparison
    // is SQL (`PasswordHash = @passwordHash`), as is the write itself — so what these tests pin is
    // the endpoint's decisions: which check runs first, that nothing is written until all of them
    // pass, and that the user acted on is the token's. PasswordPolicyTests owns the complexity rule
    // and PasswordHasherTests the hashing rule; the SET statement between them has smoke tests only.

    private const string ValidNewPassword = "Str0ng!pass";

    private static ChangePasswordRequest ChangePassword(
        string current = "correct-horse",
        string @new = ValidNewPassword,
        string? confirm = null)
        => new()
        {
            CurrentPassword = current,
            NewPassword = @new,
            ConfirmNewPassword = confirm ?? @new,
        };

    /// <summary>A repo that accepts exactly one current password for "helen" and nothing else.</summary>
    private void SetupCurrentPassword(string password = "correct-horse", string userId = "helen")
    {
        _repo.Setup(r => r.VerifyPasswordAsync(userId, password, It.IsAny<CancellationToken>()))
             .ReturnsAsync(true);
        _repo.Setup(r => r.VerifyPasswordAsync(userId, It.Is<string>(p => p != password), It.IsAny<CancellationToken>()))
             .ReturnsAsync(false);
    }

    private static string BadRequestMessage(IActionResult result)
        => Assert.IsType<BadRequestObjectResult>(result).Value!.ToString()!;

    // ---- 1. The current password gates everything ----

    [Fact]
    public async Task ChangePassword_with_a_wrong_current_password_changes_nothing()
    {
        SetupCurrentPassword();

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(current: "not-my-password"), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        // The whole point: the write is never even attempted. On a strict mock an unconfigured
        // ChangePasswordAsync call throws, so this Verify is belt and braces — and it is the
        // assertion that would fail if someone reordered the checks to write first and ask later.
        _repo.Verify(
            r => r.ChangePasswordAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ChangePassword_rejects_a_wrong_current_password_with_400_not_401()
    {
        // Load-bearing, and not a style point: Angular's unauthorizedInterceptor treats any 401
        // outside the login call as an expired session — it clears session storage and redirects to
        // /login. A 401 here would sign the user out for mistyping a password box, on a page where
        // the token provably authenticated. The token was fine; the body was wrong. That is a 400.
        SetupCurrentPassword();

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(current: "not-my-password"), CancellationToken.None);

        // The status on the wire is the thing under test, so assert it rather than the CLR type.
        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_checks_the_current_password_before_anything_else()
    {
        // The specified order. A request that is wrong in every possible way is told about the
        // current password first, because that is the thing actually blocking it — and because a
        // caller who cannot prove who they are should not be walked through the complexity rule.
        SetupCurrentPassword();

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(current: "not-my-password", @new: "short", confirm: "different"),
            CancellationToken.None);

        Assert.Contains("目前密碼不正確", BadRequestMessage(result));
    }

    [Fact]
    public async Task ChangePassword_verifies_the_current_password_of_the_jwt_user()
    {
        // Strict mock, and only "helen" is configured: had the endpoint taken a user from anywhere
        // but the token, the verify call would not match this setup and the test would throw.
        SetupCurrentPassword(userId: "helen");
        _repo.Setup(r => r.ChangePasswordAsync("helen", "correct-horse", ValidNewPassword, It.IsAny<CancellationToken>()))
             .ReturnsAsync(true);

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        _repo.Verify(r => r.VerifyPasswordAsync("helen", "correct-horse", It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---- 2. Complexity ----

    [Theory]
    [InlineData("Ab1!")]          // too short, despite all four classes
    [InlineData("Abc1!de")]       // 7 — one short
    [InlineData("abcdefghij")]    // long, one class
    [InlineData("abcdefgh1")]     // long, two classes
    [InlineData("Abcdefghi")]     // long, two classes
    public async Task ChangePassword_rejects_a_new_password_that_fails_the_complexity_rule(string newPassword)
    {
        SetupCurrentPassword();

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(@new: newPassword), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        // Strict mock: nothing was written. A rejected password must not reach the database.
        _repo.Verify(
            r => r.ChangePasswordAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ChangePassword_returns_the_policy_message_verbatim_for_a_weak_password()
    {
        // The form renders this body as-is, so the endpoint must return the exact shared string —
        // not a paraphrase of it. PasswordPolicyTests pins the text itself.
        SetupCurrentPassword();

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(@new: "abcdefgh"), CancellationToken.None);

        Assert.Equal(PasswordPolicy.ViolationMessage, BadRequestMessage(result));
    }

    [Fact]
    public async Task ChangePassword_accepts_a_new_password_with_exactly_three_classes()
    {
        // "at least 3 of 4", not "all 4" — the endpoint must not be stricter than the rule it
        // publishes in its own error message.
        SetupCurrentPassword();
        _repo.Setup(r => r.ChangePasswordAsync("helen", "correct-horse", "Abcdefg1", It.IsAny<CancellationToken>()))
             .ReturnsAsync(true);

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(@new: "Abcdefg1"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task ChangePassword_checks_complexity_before_the_confirmation()
    {
        // The specified order again: a weak password is reported as weak even when the confirmation
        // also disagrees, so fixing the confirmation does not just surface a second rejection.
        SetupCurrentPassword();

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(@new: "abc", confirm: "different"), CancellationToken.None);

        Assert.Equal(PasswordPolicy.ViolationMessage, BadRequestMessage(result));
    }

    // ---- 3. Confirmation ----

    [Fact]
    public async Task ChangePassword_rejects_a_new_password_that_does_not_match_its_confirmation()
    {
        SetupCurrentPassword();

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(@new: ValidNewPassword, confirm: "Str0ng!passs"), CancellationToken.None);

        Assert.Contains("不一致", BadRequestMessage(result));
        _repo.Verify(
            r => r.ChangePasswordAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData("Str0ng!pass", "str0ng!pass")]   // differs only in case
    [InlineData("Str0ng!pass", "Str0ng!pass ")]  // differs only in a trailing space
    public async Task ChangePassword_compares_the_confirmation_exactly(string newPassword, string confirm)
    {
        // Ordinal, not culture-aware, and not trimmed: these hash differently, so accepting them as
        // equal would set a password the user cannot then log in with.
        SetupCurrentPassword();

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(@new: newPassword, confirm: confirm), CancellationToken.None);

        Assert.Contains("不一致", BadRequestMessage(result));
    }

    // ---- 4. The write ----

    [Fact]
    public async Task ChangePassword_passes_the_new_password_to_the_repository_for_the_jwt_user()
    {
        // What a mocked repo can prove about the write: the plaintext new password is handed to the
        // repository for the token's user, with the current password carried along for the WHERE
        // clause. Turning that into `SET PasswordHash = <sha256>, PasswordUpdatedTime = <now>` is
        // AuthRepository's SQL — PasswordHasherTests pins the digest, a smoke test the statement.
        SetupCurrentPassword();
        _repo.Setup(r => r.ChangePasswordAsync("helen", "correct-horse", ValidNewPassword, It.IsAny<CancellationToken>()))
             .ReturnsAsync(true);

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        _repo.Verify(
            r => r.ChangePasswordAsync("helen", "correct-horse", ValidNewPassword, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ChangePassword_uses_the_claim_userid_even_when_another_user_is_signed_in()
    {
        // The same body under a different token changes a different account's password — the
        // token's. This is UpdateProfile's rule on a higher-stakes endpoint.
        SetupCurrentPassword(userId: "mallory");
        _repo.Setup(r => r.ChangePasswordAsync("mallory", "correct-horse", ValidNewPassword, It.IsAny<CancellationToken>()))
             .ReturnsAsync(true);

        var result = await CreateControllerSignedInAs("mallory").ChangePassword(
            ChangePassword(), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        _repo.Verify(
            r => r.ChangePasswordAsync("mallory", "correct-horse", ValidNewPassword, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ChangePassword_returns_204_with_no_body_on_success()
    {
        // NoContentResult carries no value to serialize, so there is no return path for password
        // material even by accident — unlike an Ok(...) that someone might later fill in.
        SetupCurrentPassword();
        _repo.Setup(r => r.ChangePasswordAsync("helen", "correct-horse", ValidNewPassword, It.IsAny<CancellationToken>()))
             .ReturnsAsync(true);

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status204NoContent, Assert.IsType<NoContentResult>(result).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_reports_a_lost_race_rather_than_claiming_success()
    {
        // The row stopped matching the current password between the verify and the UPDATE — a
        // concurrent change, or the user deleted mid-request. Nothing was written, so the caller
        // must not be told otherwise.
        SetupCurrentPassword();
        _repo.Setup(r => r.ChangePasswordAsync("helen", "correct-horse", ValidNewPassword, It.IsAny<CancellationToken>()))
             .ReturnsAsync(false);

        var result = await CreateControllerSignedInAs("helen").ChangePassword(
            ChangePassword(), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    // ---- The body cannot name a user ----

    [Fact]
    public void ChangePasswordRequest_has_no_userid_or_hash_property_at_all()
    {
        // The structural half of "the token names the row": there is nothing for a hostile
        // `{"userId":"someone-else"}` to bind to, so the attack cannot be expressed. No hash
        // property either — the client neither sends nor receives password digests.
        var propertyNames = typeof(ChangePasswordRequest).GetProperties()
            .Select(p => p.Name).OrderBy(n => n).ToList();

        Assert.Equal(["ConfirmNewPassword", "CurrentPassword", "NewPassword"], propertyNames);
    }

    [Fact]
    public async Task ChangePassword_returns_401_when_the_token_carries_no_userid_claim()
    {
        // Strict mock: with no identity there is no row, and the endpoint must not fall back to
        // anything in the body. Not a token this API mints, but the guard is cheap.
        var controller = CreateController();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) },
        };

        var result = await controller.ChangePassword(ChangePassword(), CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
        _repo.Verify(
            r => r.VerifyPasswordAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Token_payload_contains_no_password_material()
    {
        SetupValidLogin(SampleUser());

        var body = AssertOkResponse(await CreateController().Login(Login(), CancellationToken.None));

        // The JWT payload is only base64-encoded, not encrypted — anything put in a claim is
        // readable by the client, so assert the hash never rode along.
        var payload = DecodeToken(body.AccessToken).Payload.SerializeToJson();

        Assert.DoesNotContain("password", payload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", payload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("correct-horse", payload, StringComparison.OrdinalIgnoreCase);
    }
}
