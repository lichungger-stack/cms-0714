import {
  PASSWORD_MIN_LENGTH,
  PASSWORD_POLICY_MESSAGE,
  PASSWORD_REQUIRED_CLASSES,
  isPasswordCompliant,
} from './password-policy.util';

/**
 * The client's copy of the server's complexity rule.
 *
 * These cases deliberately mirror `PasswordPolicyTests.cs` one for one. The two rules are separate
 * implementations of one specification, so a case that passes here and fails there — or vice versa
 * — is exactly the drift this file exists to catch. Neither suite can see the other; keeping the
 * tables identical is what stands in for that.
 */
describe('password policy', () => {
  describe('length', () => {
    // All four classes, and still too short — length and classes are AND-ed, not traded off.
    ['Ab1!', 'Ab1!cd', 'Ab1!cde'].forEach((password) => {
      it(`rejects "${password}" (${password.length} characters, however many classes)`, () => {
        expect(isPasswordCompliant(password)).toBe(false);
      });
    });

    it('accepts exactly 8 and rejects 7', () => {
      // The boundary itself. An off-by-one turns this pair red.
      expect(isPasswordCompliant('Abcdefg1')).toBe(true);
      expect(isPasswordCompliant('Abcdef1')).toBe(false);
    });

    it('rejects a missing or empty password', () => {
      expect(isPasswordCompliant('')).toBe(false);
      expect(isPasswordCompliant(null)).toBe(false);
      expect(isPasswordCompliant(undefined)).toBe(false);
    });

    it('does not trim before measuring', () => {
      // " Abcde1 " is 8 characters as typed and 6 trimmed. The server does not trim either, and it
      // hashes what it is given — so a form that trimmed would disagree with it about the length of
      // the very password it is about to send.
      expect(isPasswordCompliant(' Abcde1 ')).toBe(true);
      expect(isPasswordCompliant('Abcde1')).toBe(false);
    });
  });

  describe('character classes', () => {
    // Long enough, one class.
    ['abcdefghij', 'ABCDEFGHIJ', '1234567890', '!@#$%^&*()'].forEach((password) => {
      it(`rejects "${password}" — one class`, () => {
        expect(isPasswordCompliant(password)).toBe(false);
      });
    });

    // Long enough, two classes — the half of the rule a length-only check would miss.
    ['abcdefgh1', 'ABCDEFGH1', 'Abcdefghi', 'abcdefgh!', 'ABCDEFGH!', '12345678!'].forEach(
      (password) => {
        it(`rejects "${password}" — two classes`, () => {
          expect(isPasswordCompliant(password)).toBe(false);
        });
      },
    );

    // Every one of the four ways to pick 3 of 4: the rule says "at least three", so no particular
    // class is mandatory. A check that quietly required a digit would fail here.
    ['Abcdefg1', 'Abcdefg!', 'abcdef1!', 'ABCDEF1!'].forEach((password) => {
      it(`accepts "${password}" — exactly three classes`, () => {
        expect(isPasswordCompliant(password)).toBe(true);
      });
    });

    ['Abcdef1!', 'P@ssw0rd', 'Tr0ub4dor&3'].forEach((password) => {
      it(`accepts "${password}" — all four classes`, () => {
        expect(isPasswordCompliant(password)).toBe(true);
      });
    });
  });

  describe('what counts as a symbol', () => {
    // "Symbol" is the complement of the other three, so the classes partition the character set.
    // Each of these is upper + lower + symbol = 3. The .NET side uses char.IsUpper/IsLower/IsDigit
    // — Unicode Lu/Ll/Nd — which is why the regexes here are property escapes and not [A-Z]/[0-9]:
    // an ASCII-only client rule would reject passwords the server happily accepts.
    ['Abcdefg ', 'Abcdefg密', 'Abcdefg😀'].forEach((password) => {
      it(`counts a non-letter, non-digit character as a symbol in "${password}"`, () => {
        expect(isPasswordCompliant(password)).toBe(true);
      });
    });

    it('counts an emoji as two characters, as the server does', () => {
      // Both sides measure UTF-16 code units (String.length and string.Length agree), so a
      // surrogate pair is 2. "Ab1😀" is 3 + 2 = 5 — still short — while "Abcdef😀" is 8 and passes.
      expect(isPasswordCompliant('Ab1😀')).toBe(false);
      expect(isPasswordCompliant('Abcdef😀')).toBe(true);
    });
  });

  describe('the message', () => {
    it('states the whole rule in both languages', () => {
      // Byte-identical to PasswordPolicy.ViolationMessage in C#, which the API returns as its 400
      // body. The user sees this same text whether the form caught the problem or the server did,
      // so both suites pin the literal rather than trusting a reword to be copied across.
      expect(PASSWORD_POLICY_MESSAGE).toBe(
        '密碼長度至少需 8 碼，且內容須至少包含四種字元的其中三種：大寫英文／小寫英文／數字／符號\n' +
          '(Password must be at least 8 characters and contain at least 3 of the 4 classes: ' +
          'uppercase / lowercase / digit / symbol.)',
      );
    });

    it('names the numbers the rule actually enforces', () => {
      // The message spells its numbers out in prose, so nothing makes it follow the constants —
      // this is the check that notices if someone changes one without the other.
      expect(PASSWORD_MIN_LENGTH).toBe(8);
      expect(PASSWORD_REQUIRED_CLASSES).toBe(3);
      expect(PASSWORD_POLICY_MESSAGE).toContain('8');
      expect(PASSWORD_POLICY_MESSAGE).toContain('at least 3 of the 4');
    });
  });
});
