namespace CMS.API.Infrastructure;

/// <summary>
/// The complexity rule a new password must satisfy: at least <see cref="MinimumLength"/>
/// characters drawn from at least <see cref="RequiredClasses"/> of the four character classes
/// (uppercase / lowercase / digit / symbol).
/// <para>
/// This rule applies to <c>POST /api/Auth/change-password</c> only. It is deliberately **not**
/// applied to login, which must accept whatever the stored hash was made from — an existing
/// password that predates this rule (or the SysConfig <c>defaultPassword</c>, which nothing here
/// checks) still has to work, or the rule would lock people out of their own accounts rather than
/// asking them to pick a better password. It is likewise not applied to the AppUser
/// default-password/reset flow, whose password is an operator's choice in SysConfig, not a
/// caller's.
/// </para>
/// <para>
/// The client keeps a copy of this rule in <c>core/utils/password-policy.util.ts</c> so the form
/// can refuse a weak password without a round trip, and the two must agree. This copy is the one
/// that enforces: a request arriving here is checked again regardless of what the browser thought,
/// because nothing stops a caller from skipping the browser entirely.
/// </para>
/// </summary>
public static class PasswordPolicy
{
    /// <summary>Minimum length. Mirrored in <see cref="ViolationMessage"/>'s text.</summary>
    public const int MinimumLength = 8;

    /// <summary>How many of the four classes a password must draw from. Mirrored in the message.</summary>
    public const int RequiredClasses = 3;

    /// <summary>
    /// The message a non-compliant password is rejected with, shown verbatim in the UI (the API
    /// returns this exact string as the 400 body). Bilingual, like the rest of the app's labels.
    /// <para>
    /// It states the whole rule rather than which half failed. That is not reticence — unlike
    /// login this endpoint has nothing to hide from a caller asking about their own password — it
    /// is that "too short" and "too few classes" are the same instruction to the user: pick a
    /// better password, here is what counts as one.
    /// </para>
    /// <para>
    /// The numbers are spelled out here rather than interpolated from <see cref="MinimumLength"/>
    /// and <see cref="RequiredClasses"/>: "三" cannot be produced from an int anyway, so a half-
    /// interpolated string would look kept-in-step while silently drifting. Change a constant and
    /// you must change this text — and its twin in <c>password-policy.util.ts</c>.
    /// </para>
    /// </summary>
    public const string ViolationMessage =
        "密碼長度至少需 8 碼，且內容須至少包含四種字元的其中三種：大寫英文／小寫英文／數字／符號\n"
        + "(Password must be at least 8 characters and contain at least 3 of the 4 classes: "
        + "uppercase / lowercase / digit / symbol.)";

    /// <summary>
    /// True when <paramref name="password"/> satisfies the rule. Never trims, never normalises:
    /// a password is the exact characters the user typed, spaces included.
    /// </summary>
    public static bool IsCompliant(string? password)
    {
        if (password is null || password.Length < MinimumLength)
            return false;

        // "Symbol" is defined as the complement of the other three rather than as a list of
        // punctuation, so the four classes partition the character set: every character a user can
        // type counts toward exactly one class, and nothing falls through uncounted. A password of
        // CJK or emoji therefore reads as "symbol" — lenient by design, since the alternative is
        // an unlisted character silently counting for nothing.
        var classes = 0;
        if (password.Any(char.IsUpper)) classes++;
        if (password.Any(char.IsLower)) classes++;
        if (password.Any(char.IsDigit)) classes++;
        if (password.Any(c => !char.IsUpper(c) && !char.IsLower(c) && !char.IsDigit(c))) classes++;

        return classes >= RequiredClasses;
    }
}
