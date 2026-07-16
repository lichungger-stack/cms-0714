using System.Security.Cryptography;
using System.Text;
using CMS.API.Infrastructure;
using CMS.API.Repositories;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// The default-password rule behind <c>POST /api/appusers/{id}/reset-password</c>: the SysConfig
/// <c>appConfig</c> blob in, the value that lands in <c>PasswordHash</c> out.
/// <para>
/// A pure-function suite, like <see cref="PasswordPolicyTests"/> and <see cref="PasswordHasherTests"/>
/// and for the same reason — with no database and no middleware between the test and the thing, this
/// proves the rule outright rather than a controller's contract. The controller tests can only show
/// that <c>ResetPasswordAsync</c> was called; this shows what that call is obliged to compute.
/// </para>
/// <para>
/// What it deliberately does <b>not</b> cover: the SELECT that fetches the blob and the UPDATE that
/// writes the hash and stamps <c>PasswordUpdatedTime</c>. Those are SQL, which this project has no
/// automated coverage for at all (<c>docs/backend-conventions.md</c>) — they are smoke-tested against
/// the live DB instead.
/// </para>
/// </summary>
public class AppUserDefaultPasswordTests
{
    /// <summary>A stand-in for the real SysConfig row — same shape, invented values.</summary>
    private static string AppConfig(string defaultPassword) =>
        $$"""
        {"defaultPassword":"{{defaultPassword}}","symmetricSecurityKey":"cms-test-signing-key-0123456789ab"}
        """;

    [Fact]
    public void Hashes_the_defaultPassword_from_the_appConfig_blob()
    {
        var hash = AppUserRepository.DefaultPasswordHashFrom(AppConfig("Passw0rd!"));

        Assert.Equal(PasswordHasher.Sha256Hex("Passw0rd!"), hash);
    }

    [Fact]
    public void Produces_sha256_of_the_default_password_as_lowercase_hex()
    {
        // Computed here from the framework rather than taken from PasswordHasher, so this test
        // fails if *both* sides drift together. It is the whole claim in the feature request —
        // "PasswordHash = SHA256(defaultPassword)" — stated independently of the implementation.
        var expected = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes("Passw0rd!"))).ToLowerInvariant();

        var hash = AppUserRepository.DefaultPasswordHashFrom(AppConfig("Passw0rd!"));

        Assert.Equal(expected, hash);
        Assert.Equal(64, hash.Length);
        Assert.DoesNotContain(hash, char.IsUpper);
    }

    [Fact]
    public void Never_returns_the_password_itself()
    {
        // The hash is what gets stored and the plaintext must not survive the trip in any form.
        var hash = AppUserRepository.DefaultPasswordHashFrom(AppConfig("Passw0rd!"));

        Assert.DoesNotContain("Passw0rd!", hash);
    }

    [Fact]
    public void Reads_the_default_at_call_time_rather_than_a_hard_coded_value()
    {
        // Two different blobs must give two different hashes: an operator editing SysConfig expects
        // the next reset to use the new default. A hard-coded password would pass every test above
        // and fail this one.
        var first = AppUserRepository.DefaultPasswordHashFrom(AppConfig("Passw0rd!"));
        var second = AppUserRepository.DefaultPasswordHashFrom(AppConfig("Diff3rent!"));

        Assert.NotEqual(first, second);
        Assert.Equal(PasswordHasher.Sha256Hex("Diff3rent!"), second);
    }

    [Fact]
    public void Ignores_the_other_properties_in_the_blob()
    {
        // appConfig also carries symmetricSecurityKey — the JWT signing secret. Picking the wrong
        // property would set every reset user's password to the signing key.
        var hash = AppUserRepository.DefaultPasswordHashFrom(AppConfig("Passw0rd!"));

        Assert.NotEqual(PasswordHasher.Sha256Hex("cms-test-signing-key-0123456789ab"), hash);
    }

    [Fact]
    public void Hashes_a_non_ascii_default_password_as_utf8()
    {
        // Matches PasswordHasherTests: this app is Chinese, and a default password could be too.
        var hash = AppUserRepository.DefaultPasswordHashFrom(AppConfig("密碼Aa1!"));

        Assert.Equal(PasswordHasher.Sha256Hex("密碼Aa1!"), hash);
    }

    [Fact]
    public void Accepts_a_default_password_the_complexity_policy_would_reject()
    {
        // The policy applies to change-password only. The default is an operator's choice, and
        // refusing to reset because it is weak would leave the user with no password they know.
        var weak = "abc";
        Assert.False(PasswordPolicy.IsCompliant(weak));

        var hash = AppUserRepository.DefaultPasswordHashFrom(AppConfig(weak));

        Assert.Equal(PasswordHasher.Sha256Hex(weak), hash);
    }

    // ---- Misconfiguration fails loudly rather than writing a junk hash ----

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Throws_when_the_appConfig_row_is_missing_or_blank(string? configValue)
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => AppUserRepository.DefaultPasswordHashFrom(configValue));

        Assert.Contains("appConfig", ex.Message);
    }

    [Theory]
    [InlineData("""{"symmetricSecurityKey":"x"}""")]        // property absent
    [InlineData("""{"defaultPassword":null}""")]            // present but null
    [InlineData("""{"defaultPassword":12345}""")]           // present but not a string
    public void Throws_when_defaultPassword_is_absent_or_not_a_string(string configValue)
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => AppUserRepository.DefaultPasswordHashFrom(configValue));

        Assert.Contains("defaultPassword", ex.Message);
    }

    [Fact]
    public void Throws_rather_than_hashing_an_empty_default_password()
    {
        // "" hashes perfectly well — that is exactly the danger. Every reset user would silently
        // get the hash of the empty string.
        var ex = Assert.Throws<InvalidOperationException>(
            () => AppUserRepository.DefaultPasswordHashFrom("""{"defaultPassword":""}"""));

        Assert.Contains("defaultPassword", ex.Message);
    }

    [Fact]
    public void Throws_when_the_blob_is_not_valid_json()
    {
        Assert.ThrowsAny<Exception>(
            () => AppUserRepository.DefaultPasswordHashFrom("not-json-at-all"));
    }
}
