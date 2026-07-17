using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Integration tests for the JWT bearer pipeline configured in <c>Program.cs</c>: that every
/// controller except <see cref="Controllers.AuthController"/> requires a valid Bearer token.
/// <para>
/// Unlike the rest of this project's tests these boot the real app through
/// <see cref="WebApplicationFactory{TEntryPoint}"/> — authentication and authorization are
/// middleware, so a controller-level unit test cannot see them at all. There is still no database:
/// the repositories are replaced with mocks in <see cref="WithMockedRepositories"/>, including the
/// one that would otherwise read the signing key out of SysConfig.
/// </para>
/// </summary>
public class AuthorizationTests : IClassFixture<AuthorizationTests.ApiFactory>
{
    /// <summary>A throwaway 32-byte test key — HS256's minimum. Not a real secret.</summary>
    private const string TestSigningKey = "cms-test-signing-key-0123456789ab";

    /// <summary>A protected endpoint standing in for "every controller that isn't Auth".</summary>
    private const string ProtectedUrl = "/api/approles";

    private readonly ApiFactory _factory;

    public AuthorizationTests(ApiFactory factory) => _factory = factory;

    public sealed class ApiFactory : WebApplicationFactory<Program>
    {
        /// <summary>
        /// The mocked user repository, exposed so a test can assert the repository was never
        /// reached — a 403 that still ran the reset would be the bug this feature exists to prevent.
        /// Clear <c>Invocations</c> before asserting: the factory is shared across the class, so
        /// calls from other tests accumulate here.
        /// <para>
        /// Built here rather than inside <see cref="ConfigureWebHost"/> so it exists before the
        /// first <c>CreateClient()</c> builds the host. A test that clears invocations before
        /// issuing its request would otherwise read null — and only depending on whether some
        /// earlier test in the class had already forced the host up.
        /// </para>
        /// </summary>
        public Mock<IAppUserRepository> ResetPasswordRepo { get; } = CreateAppUserRepo();

        // Reset-password: "helen" exists, "ghost" does not (the loose mock's default 0 rows would
        // say the same, but stating it makes the 404 case deliberate rather than incidental).
        // Nothing here reads SysConfig or hashes anything — the repository is mocked out entirely,
        // so these tests are about *who may call*, not what it computes.
        // AppUserDefaultPasswordTests covers the hashing rule.
        private static Mock<IAppUserRepository> CreateAppUserRepo()
        {
            var users = new Mock<IAppUserRepository>();
            users.Setup(r => r.ResetPasswordAsync("helen", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(1);
            users.Setup(r => r.ResetPasswordAsync("ghost", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(0);
            return users;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                // Swap in mocks so nothing here touches SQL Server. The IAuthRepository mock also
                // feeds SigningKeyProvider, which is what the bearer middleware validates against.
                var auth = new Mock<IAuthRepository>();
                auth.Setup(r => r.GetSigningKeyAsync(It.IsAny<CancellationToken>()))
                    .ReturnsAsync(TestSigningKey);
                auth.Setup(r => r.ValidateCredentialsAsync("helen", "correct-horse", It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new AuthenticatedUser
                    {
                        UserId = "helen",
                        UserName = "Helen Wang",
                        RoleIds = ["Admin"],
                    });
                auth.Setup(r => r.ValidateCredentialsAsync("helen", "wrong", It.IsAny<CancellationToken>()))
                    .ReturnsAsync((AuthenticatedUser?)null);

                // Only "helen" — the user the test token is issued for — can be renamed. Any other
                // userId reaching the repo falls through to the loose mock's default `false`, which
                // the controller turns into a 404. That is what gives
                // Profile_ignores_a_userid_in_the_request_body its teeth: had the endpoint taken the
                // userId from the body, the rename would miss and answer 404 instead of 200.
                auth.Setup(r => r.UpdateUserNameAsync("helen", It.IsAny<string>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(true);

                // Change-password, set up the same way and for the same reason: only "helen" — the
                // test token's user — knows "correct-horse". Any other userId, or any other current
                // password, falls through to the loose mock's default `false` and is refused, which
                // is what gives ChangePassword_ignores_a_userid_in_the_request_body its teeth.
                auth.Setup(r => r.VerifyPasswordAsync("helen", "correct-horse", It.IsAny<CancellationToken>()))
                    .ReturnsAsync(true);
                auth.Setup(r => r.ChangePasswordAsync(
                        "helen", "correct-horse", It.IsAny<string>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(true);

                var roles = new Mock<IAppRoleRepository>();
                roles.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
                     .ReturnsAsync([new AppRole { Pkid = 1, RoleId = "Admin", RoleName = "Administrator" }]);

                services.RemoveAll<IAuthRepository>();
                services.AddScoped(_ => auth.Object);
                services.RemoveAll<IAppRoleRepository>();
                services.AddScoped(_ => roles.Object);
                services.RemoveAll<IAppUserRepository>();
                services.AddScoped(_ => ResetPasswordRepo.Object);
            });
        }
    }

    /// <summary>Issues a genuine token the same way the login endpoint does.</summary>
    private static string IssueToken(params string[] roleIds)
        => new JwtTokenFactory().Create(
            new AuthenticatedUser { UserId = "helen", UserName = "Helen Wang", RoleIds = [.. roleIds] },
            TestSigningKey);

    private HttpClient ClientWith(string? token)
    {
        var client = _factory.CreateClient();
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    // ---- A protected endpoint requires a token ----

    [Fact]
    public async Task Protected_endpoint_returns_401_without_a_token()
    {
        var response = await ClientWith(null).GetAsync(ProtectedUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Protected_endpoint_returns_200_with_a_valid_token()
    {
        var response = await ClientWith(IssueToken("Admin")).GetAsync(ProtectedUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<List<AppRole>>();
        Assert.Equal("Admin", Assert.Single(body!).RoleId);
    }

    [Fact]
    public async Task Protected_endpoint_returns_401_for_a_token_signed_with_a_different_key()
    {
        // The signature — not merely the token's shape — is what the middleware checks.
        var foreignToken = new JwtTokenFactory().Create(
            new AuthenticatedUser { UserId = "helen", UserName = "Helen Wang" },
            "a-completely-different-key-000000");

        var response = await ClientWith(foreignToken).GetAsync(ProtectedUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Protected_endpoint_returns_401_for_a_malformed_token()
    {
        var response = await ClientWith("not-a-jwt").GetAsync(ProtectedUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/appusers")]
    [InlineData("/api/partners")]
    [InlineData("/api/course-groups")]
    [InlineData("/api/courses")]
    [InlineData("/api/courses/1/pdf")]
    [InlineData("/api/publishstatuses")]
    [InlineData("/api/featured-promo-items")]
    [InlineData("/api/lookups/app-roles")]
    public async Task Every_non_auth_controller_is_protected(string url)
    {
        // Guards the "authorize globally, opt out on Auth only" rule: a controller added later
        // without any [Authorize] attribute is still covered by the fallback policy, and this
        // fails the moment someone opts one out. A regression surfaces as the endpoint being
        // reached — 500 for the routes with no mocked repo behind them, 200 for /api/appusers and
        // /api/lookups/app-roles, which have one. Either way it is not a 401, so it fails here.
        var response = await ClientWith(null).GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---- Auth stays anonymous ----

    [Fact]
    public async Task Login_is_reachable_without_a_token()
    {
        var response = await ClientWith(null).PostAsJsonAsync(
            "/api/Auth/login", new LoginRequest { UserId = "helen", Password = "correct-horse" });

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.Equal("Helen Wang", body!.UserName);
        Assert.False(string.IsNullOrWhiteSpace(body.AccessToken));
    }

    [Fact]
    public async Task A_token_from_login_opens_a_protected_endpoint()
    {
        // The full round trip: no token -> log in -> reuse that exact token. This is the test that
        // would catch issue and validation drifting onto different keys.
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ProtectedUrl)).StatusCode);

        var login = await client.PostAsJsonAsync(
            "/api/Auth/login", new LoginRequest { UserId = "helen", Password = "correct-horse" });
        var token = (await login.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;

        var response = await ClientWith(token).GetAsync(ProtectedUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Failed_login_still_answers_401_from_the_endpoint_not_the_middleware()
    {
        // Both a rejected credential and a missing token are 401, so this pins that login is
        // reached at all: the endpoint's generic message is present, which the middleware's
        // bodiless 401 would not have.
        var response = await ClientWith(null).PostAsJsonAsync(
            "/api/Auth/login", new LoginRequest { UserId = "helen", Password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Invalid credentials", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unauthenticated_401_carries_a_bearer_challenge()
    {
        var response = await ClientWith(null).GetAsync(ProtectedUrl);

        Assert.Contains(response.Headers.WwwAuthenticate, h => h.Scheme == "Bearer");
    }

    // ---- ...but PUT /api/Auth/profile does not ----

    [Fact]
    public async Task Profile_requires_a_token()
    {
        // The load-bearing test for AuthController's structure. [AllowAnonymous] belongs on the
        // login action alone: the authorization middleware stops at the first IAllowAnonymous in
        // an endpoint's metadata without ever evaluating the policy, so moving the attribute up to
        // the class would make this endpoint anonymous *despite* its [Authorize] — with no compile
        // error and no warning. Only a request through the real middleware can see that, which is
        // why this lives here and not in AuthControllerTests.
        var response = await ClientWith(null).PutAsJsonAsync(
            "/api/Auth/profile", new UpdateProfileRequest { UserName = "Anonymous Rename" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Profile_ignores_a_userid_in_the_request_body()
    {
        // Hand-rolled JSON, because UpdateProfileRequest has no UserId property to serialize —
        // this sends the hostile body a real attacker would, not one the type system permits.
        var hostileBody = new StringContent(
            """{"userId":"someone-else","roles":["Admin"],"userName":"Renamed By Helen"}""",
            Encoding.UTF8,
            "application/json");

        var response = await ClientWith(IssueToken("User")).PutAsync("/api/Auth/profile", hostileBody);

        // 200 rather than 404 proves the repo was asked to rename "helen" (the token's user) and
        // not "someone-else"; the echoed userId confirms which identity won.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ProfileResponse>();
        Assert.Equal("helen", body!.UserId);
        Assert.Equal("Renamed By Helen", body.UserName);
    }

    [Fact]
    public async Task Profile_updates_the_username_with_a_token_from_a_real_login()
    {
        // End to end through the middleware: log in, then spend that exact token on the rename.
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync(
            "/api/Auth/login", new LoginRequest { UserId = "helen", Password = "correct-horse" });
        var token = (await login.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;

        var response = await ClientWith(token).PutAsJsonAsync(
            "/api/Auth/profile", new UpdateProfileRequest { UserName = "陳大文" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ProfileResponse>();
        Assert.Equal("helen", body!.UserId);
        // Non-ASCII survives the round trip — userName is Chinese in this app.
        Assert.Equal("陳大文", body.UserName);
    }

    [Fact]
    public async Task Profile_rejects_a_blank_username_with_400_not_401()
    {
        // Pins that the request got past authorization and was refused on its merits — a 401 here
        // would mean the token never authenticated and the validation was never reached.
        var response = await ClientWith(IssueToken("User")).PutAsJsonAsync(
            "/api/Auth/profile", new UpdateProfileRequest { UserName = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- ...nor does POST /api/Auth/change-password ----

    private static ChangePasswordRequest ChangePasswordBody(
        string current = "correct-horse", string @new = "Str0ng!pass")
        => new() { CurrentPassword = current, NewPassword = @new, ConfirmNewPassword = @new };

    [Fact]
    public async Task ChangePassword_requires_a_token()
    {
        // The same load-bearing test as Profile_requires_a_token, and it needs its own case rather
        // than trusting that one: [AllowAnonymous] moving up to the class would make *every* action
        // here anonymous, so each protected action has to say so itself. Anonymously changing a
        // password is the worst version of that bug — and only a request through the real
        // middleware can see it.
        var response = await ClientWith(null).PostAsJsonAsync(
            "/api/Auth/change-password", ChangePasswordBody());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_ignores_a_userid_in_the_request_body()
    {
        // Hand-rolled JSON: ChangePasswordRequest has no UserId to serialize, so this is the
        // hostile body a real attacker would send rather than one the type system permits.
        var hostileBody = new StringContent(
            """
            {"userId":"someone-else","currentPassword":"correct-horse",
             "newPassword":"Str0ng!pass","confirmNewPassword":"Str0ng!pass"}
            """,
            Encoding.UTF8,
            "application/json");

        var response = await ClientWith(IssueToken("User")).PostAsync("/api/Auth/change-password", hostileBody);

        // 204 rather than 400 proves the token's user was the one verified and changed: only
        // "helen" has a mock accepting "correct-horse", so had the endpoint read the body's userId,
        // the verify would have missed and answered 400.
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_with_a_token_from_a_real_login_returns_204_and_no_body()
    {
        // End to end through the middleware: log in, then spend that exact token on the change.
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync(
            "/api/Auth/login", new LoginRequest { UserId = "helen", Password = "correct-horse" });
        var token = (await login.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;

        var response = await ClientWith(token).PostAsJsonAsync(
            "/api/Auth/change-password", ChangePasswordBody());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        // Nothing comes back — in particular no hash, and no re-minted token.
        Assert.Equal("", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ChangePassword_rejects_a_wrong_current_password_with_400_not_401()
    {
        // The status that decides whether a typo costs the user their session: Angular's
        // unauthorizedInterceptor clears session storage and redirects on any non-login 401, so a
        // 401 here would sign the user out mid-form. Asserted through the real pipeline because
        // that is where a stray [Authorize]-adjacent change or a rethrown 401 would show up.
        var response = await ClientWith(IssueToken("User")).PostAsJsonAsync(
            "/api/Auth/change-password", ChangePasswordBody(current: "not-my-password"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_returns_the_bilingual_policy_message_for_a_weak_password()
    {
        // The form shows this body verbatim, so it has to survive the whole pipeline — including
        // JSON/UTF-8 encoding of the Chinese half, which is the part a wire-level test can check
        // and a controller unit test cannot.
        var response = await ClientWith(IssueToken("User")).PostAsJsonAsync(
            "/api/Auth/change-password", ChangePasswordBody(@new: "abcdefgh"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("密碼長度至少需 8 碼", body);
        Assert.Contains("uppercase / lowercase / digit / symbol", body);
    }

    // ---- Reset-password is Admin-only ----
    //
    // The API's one real server-side role boundary, so unlike the rest of this file these tests are
    // not about *a* token being present but about *whose*. [Authorize(Roles = "Admin")] is evaluated
    // by the authorization middleware, which a controller unit test cannot see at all:
    // AppUsersControllerTests calls ResetPassword as a plain method and the attribute never runs, so
    // it would pass just as happily with the attribute deleted. This file is the only place the
    // restriction is actually proven.

    private const string ResetPasswordUrl = "/api/appusers/helen/reset-password";

    private static HttpContent EmptyBody() => new StringContent("", Encoding.UTF8, "application/json");

    [Fact]
    public async Task ResetPassword_returns_401_without_a_token()
    {
        var response = await ClientWith(null).PostAsync(ResetPasswordUrl, EmptyBody());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_returns_403_for_a_signed_in_non_admin()
    {
        // The headline requirement: hiding the button is not the control. This is a genuine token —
        // the caller is authenticated, just not permitted — so 403, not 401. That distinction is
        // load-bearing on the client: Angular's unauthorizedInterceptor clears the session and
        // redirects on any non-login 401, so answering 401 here would sign a non-Admin out of the
        // app for clicking a button they should never have been shown.
        _factory.ResetPasswordRepo.Invocations.Clear();

        var response = await ClientWith(IssueToken("User")).PostAsync(ResetPasswordUrl, EmptyBody());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        // ...and it was refused *before* the reset ran. A 403 returned after the password had
        // already been overwritten would satisfy the status assertion and still be the exact bug
        // this endpoint's gate exists to prevent.
        _factory.ResetPasswordRepo.Verify(
            r => r.ResetPasswordAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ResetPassword_returns_403_for_a_token_with_no_roles_at_all()
    {
        // rolesFromToken's 0-role case, server side: no `role` claim is written at all, so this
        // pins that a missing claim is refused rather than treated as unrestricted.
        _factory.ResetPasswordRepo.Invocations.Clear();

        var response = await ClientWith(IssueToken()).PostAsync(ResetPasswordUrl, EmptyBody());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        _factory.ResetPasswordRepo.Verify(
            r => r.ResetPasswordAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ResetPassword_returns_204_and_no_body_for_an_admin()
    {
        var response = await ClientWith(IssueToken("Admin")).PostAsync(ResetPasswordUrl, EmptyBody());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        // Nothing comes back — no password, no hash, nothing to leak. The client learns only that
        // it worked.
        Assert.Equal("", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ResetPassword_accepts_an_admin_who_holds_other_roles_too()
    {
        // A single `role` claim serializes as a bare string and several as an array — the shape the
        // client's rolesFromToken has to special-case. This is the multi-role shape; the test above
        // is the single-role one. Both must satisfy the attribute.
        var response = await ClientWith(IssueToken("User", "Admin")).PostAsync(ResetPasswordUrl, EmptyBody());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_resets_the_user_named_in_the_route()
    {
        _factory.ResetPasswordRepo.Invocations.Clear();

        var response = await ClientWith(IssueToken("Admin")).PostAsync(ResetPasswordUrl, EmptyBody());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        // The target is the route's user, not the caller's own token — an Admin resets *other*
        // people's passwords, which is the whole point of the endpoint.
        _factory.ResetPasswordRepo.Verify(
            r => r.ResetPasswordAsync("helen", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ResetPassword_returns_404_for_an_unknown_user_even_for_an_admin()
    {
        var response = await ClientWith(IssueToken("Admin"))
            .PostAsync("/api/appusers/ghost/reset-password", EmptyBody());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_checks_the_role_before_the_user_exists()
    {
        // A non-Admin must not be able to tell a real user from an invented one by the status they
        // get back. Both are 403 — the 404 above is Admin-only knowledge, and this endpoint is not
        // a probe for which user ids exist (the same reticence login's single 401 buys).
        var response = await ClientWith(IssueToken("User"))
            .PostAsync("/api/appusers/ghost/reset-password", EmptyBody());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
