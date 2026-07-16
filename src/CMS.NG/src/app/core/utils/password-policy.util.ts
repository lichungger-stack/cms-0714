/**
 * The new-password complexity rule for the Change Password form: length >= 8, drawn from at least
 * 3 of the 4 character classes (uppercase / lowercase / digit / symbol).
 *
 * This is a **copy** of the server's rule (`Infrastructure/PasswordPolicy.cs`), kept here so the
 * form can refuse a weak password without a round trip — the same arrangement as `week.util.ts` and
 * `WeekRange.cs`, and with the same obligation: the two must agree. The server's copy is the one
 * that enforces. Nothing here is a security boundary; a caller who skips the browser is checked
 * server-side regardless, and the endpoint re-runs every one of these rules.
 *
 * The class definitions mirror .NET exactly, which is why they are Unicode property escapes rather
 * than `[A-Z]`/`[a-z]`/`[0-9]`: `char.IsUpper`/`IsLower`/`IsDigit` are the Unicode categories Lu /
 * Ll / Nd, so an ASCII-only regex here would reject passwords the server accepts. Length counts
 * UTF-16 code units on both sides (`string.Length` and `String.prototype.length` agree, including
 * counting an emoji as 2).
 */

/** Minimum length. Mirrors `PasswordPolicy.MinimumLength`. */
export const PASSWORD_MIN_LENGTH = 8;

/** How many of the four classes are required. Mirrors `PasswordPolicy.RequiredClasses`. */
export const PASSWORD_REQUIRED_CLASSES = 3;

/**
 * The message shown when a password fails the rule — byte-identical to
 * `PasswordPolicy.ViolationMessage`, which the API returns as its 400 body. The user must see the
 * same text whether the form caught the problem or the server did, so these two strings are one
 * string in two languages' worth of syntax. Rendered with `white-space: pre-line`, hence the `\n`.
 */
export const PASSWORD_POLICY_MESSAGE =
  '密碼長度至少需 8 碼，且內容須至少包含四種字元的其中三種：大寫英文／小寫英文／數字／符號\n' +
  '(Password must be at least 8 characters and contain at least 3 of the 4 classes: ' +
  'uppercase / lowercase / digit / symbol.)';

/**
 * True when `password` satisfies the rule. Never trims: a password is the exact characters the
 * user typed, spaces included — trimming here would measure a different string than the one that
 * gets hashed.
 */
export function isPasswordCompliant(password: string | null | undefined): boolean {
  if (!password || password.length < PASSWORD_MIN_LENGTH) return false;

  const hasUpper = /\p{Lu}/u.test(password);
  const hasLower = /\p{Ll}/u.test(password);
  const hasDigit = /\p{Nd}/u.test(password);
  // "Symbol" is the complement of the other three rather than a punctuation list, so the four
  // classes partition the character set and nothing typeable goes uncounted.
  const hasSymbol = /[^\p{Lu}\p{Ll}\p{Nd}]/u.test(password);

  return [hasUpper, hasLower, hasDigit, hasSymbol].filter(Boolean).length >= PASSWORD_REQUIRED_CLASSES;
}
