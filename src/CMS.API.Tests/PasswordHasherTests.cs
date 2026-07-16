using CMS.API.Infrastructure;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Pins the one hashing rule — SHA-256 of the UTF-8 bytes, lowercase hex — that login, the AppUser
/// default-password/reset flow and change-password all share.
/// <para>
/// This matters more than a one-line helper usually would. Every one of those flows compares or
/// writes <c>PasswordHash</c> inside SQL, where no test can see it; what they have in common is
/// this function. So "change-password stores SHA-256 of the new password" is covered here at the
/// hashing rule, and in <c>AuthControllerTests</c> at the plumbing that carries the new password to
/// the repository — but the <c>SET PasswordHash = ...</c> statement between them is repository SQL,
/// which this project covers by smoke test only (<c>docs/backend-conventions.md</c>).
/// </para>
/// </summary>
public class PasswordHasherTests
{
    [Theory]
    // Published SHA-256 vectors — independent of this codebase, so they catch the algorithm or the
    // encoding being swapped, not merely changed consistently across a rename.
    [InlineData("", "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855")]
    [InlineData("abc", "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
    [InlineData("password", "5e884898da28047151d0e56f8dc6292773603d0d6aabbdd62a11ef721d1542d8")]
    public void Sha256Hex_matches_the_published_vector(string value, string expected)
    {
        Assert.Equal(expected, PasswordHasher.Sha256Hex(value));
    }

    [Fact]
    public void Sha256Hex_returns_64_lowercase_hex_characters()
    {
        // The stored column holds 64-char lowercase hex. Convert.ToHexString returns *upper* case,
        // so the ToLowerInvariant in the helper is load-bearing: without it every comparison in
        // SQL against an existing row fails, and a changed password could never be logged in with.
        var hash = PasswordHasher.Sha256Hex("Abcdef1!");

        Assert.Equal(64, hash.Length);
        Assert.Matches("^[0-9a-f]{64}$", hash);
    }

    [Theory]
    // SHA-256 of the UTF-8 bytes, computed independently of this codebase. This app's users type
    // Chinese: hashing UTF-16 or an ANSI codepage would give a different digest for the same typed
    // password, and these vectors are what would notice.
    [InlineData("密碼", "ef8b49458c14f6596350242ed373a70d63b8ba1332b01cd6f9802335aeae637c")]
    [InlineData("密碼1Abc", "2047e24614cb39e6f38851e3136009ee81ced665a1a1122c27077ff46851d127")]
    public void Sha256Hex_hashes_the_utf8_bytes_of_a_non_ascii_password(string value, string expected)
    {
        Assert.Equal(expected, PasswordHasher.Sha256Hex(value));
    }

    [Fact]
    public void Sha256Hex_is_case_and_whitespace_sensitive()
    {
        // Each of these is a different password and must hash differently — the policy deliberately
        // does not trim, so " x" and "x" have to stay distinguishable all the way down.
        var distinct = new[] { "Abcdef1!", "abcdef1!", " Abcdef1!", "Abcdef1! " }
            .Select(PasswordHasher.Sha256Hex)
            .Distinct()
            .Count();

        Assert.Equal(4, distinct);
    }
}
