using CMS.API.Infrastructure;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// The new-password complexity rule enforced by <c>POST /api/Auth/change-password</c>: length >= 8
/// and at least 3 of the 4 character classes (uppercase / lowercase / digit / symbol).
/// <para>
/// <see cref="PasswordPolicy"/> is a pure function, so unlike the credential rules in
/// <c>AuthRepository</c>'s SQL it is fully testable here — this file is the rule's actual
/// regression net. <c>AuthControllerTests</c> only proves the endpoint *applies* it.
/// </para>
/// </summary>
public class PasswordPolicyTests
{
    // ---- Length ----

    [Theory]
    [InlineData("Ab1!")]          // 4 — all four classes and still too short
    [InlineData("Ab1!cd")]        // 6
    [InlineData("Ab1!cde")]       // 7 — one short of the boundary
    public void Rejects_a_password_shorter_than_8_however_many_classes_it_has(string password)
    {
        // Length and classes are AND-ed, not traded off: four classes do not buy a short password in.
        Assert.False(PasswordPolicy.IsCompliant(password));
    }

    [Fact]
    public void Accepts_a_password_of_exactly_8_with_enough_classes()
    {
        // The boundary itself: 8 is compliant, 7 is not. An off-by-one turns this pair red.
        Assert.True(PasswordPolicy.IsCompliant("Abcdefg1"));
        Assert.False(PasswordPolicy.IsCompliant("Abcdef1"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Rejects_a_missing_or_empty_password(string? password)
    {
        Assert.False(PasswordPolicy.IsCompliant(password));
    }

    // ---- Classes ----

    [Theory]
    [InlineData("abcdefghij")]    // lower only
    [InlineData("ABCDEFGHIJ")]    // upper only
    [InlineData("1234567890")]    // digit only
    [InlineData("!@#$%^&*()")]    // symbol only
    public void Rejects_a_long_password_drawn_from_one_class(string password)
    {
        Assert.False(PasswordPolicy.IsCompliant(password));
    }

    [Theory]
    [InlineData("abcdefgh1")]     // lower + digit
    [InlineData("ABCDEFGH1")]     // upper + digit
    [InlineData("Abcdefghi")]     // upper + lower
    [InlineData("abcdefgh!")]     // lower + symbol
    [InlineData("ABCDEFGH!")]     // upper + symbol
    [InlineData("12345678!")]     // digit + symbol
    public void Rejects_a_long_password_drawn_from_only_two_classes(string password)
    {
        // Long enough, but 2 of 4 — the half of the rule a length-only check would miss.
        Assert.False(PasswordPolicy.IsCompliant(password));
    }

    [Theory]
    [InlineData("Abcdefg1")]      // upper + lower + digit
    [InlineData("Abcdefg!")]      // upper + lower + symbol
    [InlineData("abcdef1!")]      // lower + digit + symbol
    [InlineData("ABCDEF1!")]      // upper + digit + symbol
    public void Accepts_a_password_drawn_from_exactly_three_classes(string password)
    {
        // Every one of the four ways to pick 3 of 4 — the rule says "at least three", so no
        // particular class is mandatory. A check that quietly required, say, a digit fails here.
        Assert.True(PasswordPolicy.IsCompliant(password));
    }

    [Theory]
    [InlineData("Abcdef1!")]
    [InlineData("P@ssw0rd")]
    [InlineData("Tr0ub4dor&3")]
    public void Accepts_a_password_drawn_from_all_four_classes(string password)
    {
        Assert.True(PasswordPolicy.IsCompliant(password));
    }

    // ---- What counts as a symbol ----

    [Theory]
    [InlineData("Abcdefg ")]      // a space is not upper, lower or digit -> symbol
    [InlineData("Abcdefg密")]     // CJK: a letter, but neither uppercase nor lowercase -> symbol
    [InlineData("Abcdefg😀")]     // outside the BMP -> symbol
    public void Counts_anything_that_is_not_upper_lower_or_digit_as_a_symbol(string password)
    {
        // "Symbol" is the complement of the other three, so the four classes partition the
        // character set and nothing typeable goes uncounted. Each of these is upper + lower +
        // symbol = 3 classes. Lenient by design — the alternative is a character that counts for
        // nothing because it was not on a punctuation list.
        Assert.True(PasswordPolicy.IsCompliant(password));
    }

    [Fact]
    public void Does_not_trim_the_password()
    {
        // Leading/trailing spaces are characters the user typed and the hash will include them, so
        // the policy has to measure the password as typed. " Abcde1 " is 8 characters as typed and
        // 6 once trimmed — a policy that trimmed would reject a password it would then have hashed
        // and accepted at login. The second assert is the contrast: 6 really is too short.
        Assert.True(PasswordPolicy.IsCompliant(" Abcde1 "));
        Assert.False(PasswordPolicy.IsCompliant("Abcde1"));
    }

    // ---- The message ----

    [Fact]
    public void Violation_message_states_the_whole_rule_in_both_languages()
    {
        // This exact string is specified by the feature and rendered verbatim in the form, so pin
        // it rather than let a well-meaning reword drift from the client's copy in
        // core/utils/password-policy.util.ts (which has a twin of this assertion).
        Assert.Equal(
            "密碼長度至少需 8 碼，且內容須至少包含四種字元的其中三種：大寫英文／小寫英文／數字／符號\n"
            + "(Password must be at least 8 characters and contain at least 3 of the 4 classes: "
            + "uppercase / lowercase / digit / symbol.)",
            PasswordPolicy.ViolationMessage);
    }

    [Fact]
    public void Violation_message_never_echoes_the_password()
    {
        // A constant cannot, but this pins that it stays one: the moment someone "helpfully"
        // interpolates the rejected password into the message, it lands in the response body and
        // any log that records it.
        Assert.DoesNotContain("{", PasswordPolicy.ViolationMessage);
    }
}
