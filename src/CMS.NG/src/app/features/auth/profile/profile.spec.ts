import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { Profile } from './profile';
import { Shell } from '@core/layout/shell/shell';
import {
  AUTH_PROFILE_KEY,
  AuthService,
  CHANGE_PASSWORD_URL,
  PROFILE_URL,
} from '@core/services/auth.service';
import { fakeJwtWithRoles } from '@core/testing/fake-jwt';
import { PASSWORD_POLICY_MESSAGE } from '@core/utils/password-policy.util';

describe('Profile', () => {
  let http: HttpTestingController;

  /** Seeds a session the way a real login would, token claims and all. */
  function signIn(roles: string[] = ['Admin', 'User'], userId = 'helen', userName = '王小明'): void {
    sessionStorage.setItem(
      AUTH_PROFILE_KEY,
      JSON.stringify({ userId, userName, accessToken: fakeJwtWithRoles(roles, userId, userName) }),
    );
  }

  function render(): ComponentFixture<Profile> {
    const fixture = TestBed.createComponent(Profile);
    fixture.detectChanges();
    return fixture;
  }

  const el = (fixture: ComponentFixture<unknown>) => fixture.nativeElement as HTMLElement;
  const userNameInput = (fixture: ComponentFixture<unknown>) =>
    el(fixture).querySelector<HTMLInputElement>('#userName')!;

  /**
   * The page holds two independent forms — rename first, change-password second — so every helper
   * has to say which one it means rather than taking whichever comes first.
   */
  const forms = (fixture: ComponentFixture<unknown>) => el(fixture).querySelectorAll('form');
  const profileForm = (fixture: ComponentFixture<unknown>) => forms(fixture)[0];
  const passwordForm = (fixture: ComponentFixture<unknown>) => forms(fixture)[1];

  /** Types into a box the way a user would, so the form control actually updates. */
  function typeInto(fixture: ComponentFixture<unknown>, selector: string, value: string): void {
    const input = el(fixture).querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  function type(fixture: ComponentFixture<unknown>, value: string): void {
    typeInto(fixture, '#userName', value);
  }

  function submit(fixture: ComponentFixture<unknown>): void {
    profileForm(fixture).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  /** Fills the three password boxes. Each defaults to a value that passes on its own. */
  function fillPasswordForm(
    fixture: ComponentFixture<unknown>,
    {
      current = 'correct-horse',
      next = 'Str0ng!pass',
      confirm = next,
    }: { current?: string; next?: string; confirm?: string } = {},
  ): void {
    typeInto(fixture, '#currentPassword', current);
    typeInto(fixture, '#newPassword', next);
    typeInto(fixture, '#confirmNewPassword', confirm);
  }

  function submitPasswordForm(fixture: ComponentFixture<unknown>): void {
    passwordForm(fixture).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  beforeEach(() => {
    // Session storage leaks between specs otherwise.
    sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [Profile],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    sessionStorage.clear();
  });

  // ---- Read-only: UserId and roles ----

  it('shows the UserId as read-only', () => {
    signIn(['User'], 'helen');

    const input = el(render()).querySelector<HTMLInputElement>('#userId')!;

    expect(input.value).toBe('helen');
    expect(input.readOnly).toBe(true);
  });

  it('has no editable control bound to UserId', () => {
    signIn(['User'], 'helen');
    const fixture = render();

    // The only thing the form can submit is the name — UserId is markup, not a form control.
    expect(Object.keys(fixture.componentInstance['form'].controls)).toEqual(['userName']);
    expect(el(fixture).querySelector('#userId')!.hasAttribute('formControlName')).toBe(false);
  });

  it('shows every role from the token, with nothing to edit them', () => {
    signIn(['Admin', 'User']);
    const root = el(render());

    expect(root.textContent).toContain('Admin');
    expect(root.textContent).toContain('User');
    // Roles are display-only: no input, select or checkbox anywhere in the roles card.
    const rolesCard = [...root.querySelectorAll('.page-card')].find((c) =>
      c.textContent?.includes('角色'),
    )!;
    expect(rolesCard.querySelectorAll('input, select, textarea, p-multiselect').length).toBe(0);
  });

  it('shows a single-role user’s role', () => {
    // A one-role token carries `role` as a bare string, not an array — the shape a naive read gets
    // wrong (see @core/utils/jwt.util).
    signIn(['Admin']);

    expect(el(render()).textContent).toContain('Admin');
  });

  it('shows the roles read from the token rather than fetching them', () => {
    signIn(['Editor']);

    expect(el(render()).textContent).toContain('Editor');
    // afterEach's http.verify() would fail on a stray GET, but assert it outright: roles must
    // never become an API call.
    http.expectNone(() => true);
  });

  it('prefills UserName with the signed-in name', () => {
    signIn(['User'], 'helen', '王小明');

    expect(userNameInput(render()).value).toBe('王小明');
  });

  // ---- Saving ----

  it('saves the new UserName and updates the shell header', () => {
    signIn(['Admin'], 'helen', '王小明');
    const fixture = render();

    type(fixture, '陳大文');
    submit(fixture);

    const request = http.expectOne(PROFILE_URL);
    expect(request.request.method).toBe('PUT');
    // The body carries the name and nothing else — the server takes the user from the JWT.
    expect(request.request.body).toEqual({ userName: '陳大文' });
    request.flush({ userId: 'helen', userName: '陳大文' });
    fixture.detectChanges();

    // The shell is the actual assertion: render it fresh and it must show the new name.
    const shell = TestBed.createComponent(Shell);
    shell.detectChanges();
    expect((shell.nativeElement as HTMLElement).querySelector('.topbar-user__name')!.textContent)
      .toContain('陳大文');
  });

  it('writes the new UserName to session storage, keeping the userId and token', () => {
    signIn(['Admin'], 'helen', '王小明');
    const tokenBefore = JSON.parse(sessionStorage.getItem(AUTH_PROFILE_KEY)!).accessToken;
    const fixture = render();

    type(fixture, '陳大文');
    submit(fixture);
    http.expectOne(PROFILE_URL).flush({ userId: 'helen', userName: '陳大文' });

    // Survives a reload, and the session still belongs to the same user with the same token.
    const stored = JSON.parse(sessionStorage.getItem(AUTH_PROFILE_KEY)!);
    expect(stored).toEqual({ userId: 'helen', userName: '陳大文', accessToken: tokenBefore });
  });

  it('stores the server’s trimmed name, not the typed one', () => {
    signIn(['Admin'], 'helen', '王小明');
    const fixture = render();

    type(fixture, '  陳大文  ');
    submit(fixture);

    // Trimmed client-side on the way out...
    const request = http.expectOne(PROFILE_URL);
    expect(request.request.body).toEqual({ userName: '陳大文' });
    // ...and what gets stored is the server's echo, which is the row's actual value.
    request.flush({ userId: 'helen', userName: '陳大文' });

    expect(TestBed.inject(AuthService).userName()).toBe('陳大文');
  });

  it('does not save an empty UserName', () => {
    signIn(['Admin'], 'helen', '王小明');
    const fixture = render();

    type(fixture, '');
    submit(fixture);

    // No request at all — afterEach's verify() catches one that slipped out.
    http.expectNone(PROFILE_URL);
    expect(el(fixture).textContent).toContain('使用者名稱為必填');
  });

  it('does not save a whitespace-only UserName', () => {
    signIn(['Admin'], 'helen', '王小明');
    const fixture = render();

    type(fixture, '    ');
    submit(fixture);

    http.expectNone(PROFILE_URL);
    expect(el(fixture).textContent).toContain('使用者名稱為必填');
  });

  it('leaves the stored name alone when the save fails', () => {
    signIn(['Admin'], 'helen', '王小明');
    const fixture = render();

    type(fixture, '陳大文');
    submit(fixture);
    http.expectOne(PROFILE_URL).flush('nope', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    // The shell must not show a name the database never accepted.
    expect(TestBed.inject(AuthService).userName()).toBe('王小明');
    expect(JSON.parse(sessionStorage.getItem(AUTH_PROFILE_KEY)!).userName).toBe('王小明');
  });

  // ---- Change Password: client-side validation ----
  //
  // What these pin is the form refusing to send a request it can already tell is bad, and rendering
  // what the server says when only the server can tell. The rules themselves live in
  // password-policy.util.spec.ts (the table) and in the API (the enforcement) — a form is a
  // courtesy to the user, never the boundary, so nothing here should read as proving a password
  // *cannot* be weak.

  describe('change password', () => {
    it('renders the password form as a form of its own, separate from the rename', () => {
      // Not cosmetic: nesting them would be invalid HTML and would wire the toolbar's 儲存 button
      // to the password fields' validity.
      signIn(['User'], 'helen');
      const fixture = render();

      expect(forms(fixture).length).toBe(2);
      expect(passwordForm(fixture).contains(el(fixture).querySelector('#currentPassword'))).toBe(true);
      expect(profileForm(fixture).contains(el(fixture).querySelector('#currentPassword'))).toBe(false);
    });

    it('sends the three passwords and nothing else', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      fillPasswordForm(fixture);
      submitPasswordForm(fixture);

      const request = http.expectOne(CHANGE_PASSWORD_URL);
      expect(request.request.method).toBe('POST');
      // No userId: the server takes it from the JWT. No hash: the client does not hash.
      expect(request.request.body).toEqual({
        currentPassword: 'correct-horse',
        newPassword: 'Str0ng!pass',
        confirmNewPassword: 'Str0ng!pass',
      });
      request.flush(null, { status: 204, statusText: 'No Content' });
    });

    it('does not send the password until every box is filled in', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      submitPasswordForm(fixture);

      // afterEach's http.verify() would also catch this, but assert it where the reason is visible.
      http.expectNone(CHANGE_PASSWORD_URL);
      expect(el(fixture).textContent).toContain('目前密碼為必填');
      expect(el(fixture).textContent).toContain('新密碼為必填');
      expect(el(fixture).textContent).toContain('確認新密碼為必填');
    });

    it('does not send a new password that fails the complexity rule', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      // Long enough, but only two of the four classes.
      fillPasswordForm(fixture, { next: 'abcdefgh1' });
      submitPasswordForm(fixture);

      http.expectNone(CHANGE_PASSWORD_URL);
    });

    it('does not send a new password shorter than 8', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      // All four classes, still too short — the form must apply both halves of the rule.
      fillPasswordForm(fixture, { next: 'Ab1!cde' });
      submitPasswordForm(fixture);

      http.expectNone(CHANGE_PASSWORD_URL);
    });

    it('shows the bilingual policy message when the new password is too weak', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      fillPasswordForm(fixture, { next: 'abcdefgh' });
      submitPasswordForm(fixture);

      // The exact shared string — the same one the API would have returned, so the user reads the
      // same sentence whichever side noticed.
      const text = el(fixture).textContent!;
      expect(text).toContain('密碼長度至少需 8 碼');
      expect(text).toContain('大寫英文／小寫英文／數字／符號');
      expect(text).toContain('uppercase / lowercase / digit / symbol');
    });

    it('accepts a new password with exactly three of the four classes', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      // "at least 3 of 4" — the form must not be stricter than the message it shows.
      fillPasswordForm(fixture, { next: 'Abcdefg1' });
      submitPasswordForm(fixture);

      http.expectOne(CHANGE_PASSWORD_URL).flush(null, { status: 204, statusText: 'No Content' });
    });

    it('does not send when the confirmation does not match', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      fillPasswordForm(fixture, { next: 'Str0ng!pass', confirm: 'Str0ng!passs' });
      submitPasswordForm(fixture);

      http.expectNone(CHANGE_PASSWORD_URL);
      expect(el(fixture).textContent).toContain('新密碼與確認新密碼不一致');
    });

    it('treats a confirmation differing only in case as a mismatch', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      // These hash differently, so accepting them would set a password the user cannot log in with.
      fillPasswordForm(fixture, { next: 'Str0ng!pass', confirm: 'str0ng!pass' });
      submitPasswordForm(fixture);

      http.expectNone(CHANGE_PASSWORD_URL);
      expect(el(fixture).textContent).toContain('不一致');
    });

    it('rechecks the match when the new password is edited after confirming it', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      fillPasswordForm(fixture, { next: 'Str0ng!pass' });
      // They matched a moment ago; now only the first box changes. A validator hung off the confirm
      // control alone would not re-run here and would leave a stale "matches" verdict behind.
      typeInto(fixture, '#newPassword', 'Str0ng!passX');
      submitPasswordForm(fixture);

      http.expectNone(CHANGE_PASSWORD_URL);
      expect(el(fixture).textContent).toContain('不一致');
    });

    it('does not trim the password it sends', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      // Unlike userName, spaces are part of a password: the server hashes exactly what arrives, so
      // trimming here would send a password the user could never type back at login.
      fillPasswordForm(fixture, { current: ' correct-horse ', next: ' Abcde1 ', confirm: ' Abcde1 ' });
      submitPasswordForm(fixture);

      const request = http.expectOne(CHANGE_PASSWORD_URL);
      expect(request.request.body).toEqual({
        currentPassword: ' correct-horse ',
        newPassword: ' Abcde1 ',
        confirmNewPassword: ' Abcde1 ',
      });
      request.flush(null, { status: 204, statusText: 'No Content' });
    });

    // ---- What the server says ----

    it('shows the server’s message when it rejects the current password', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      fillPasswordForm(fixture, { current: 'not-my-password' });
      submitPasswordForm(fixture);

      // A wrong current password is a 400 with the reason as a plain-text body — the one thing the
      // form cannot check for itself.
      http.expectOne(CHANGE_PASSWORD_URL).flush('目前密碼不正確\n(Current password is incorrect.)', {
        status: 400,
        statusText: 'Bad Request',
      });
      fixture.detectChanges();

      expect(el(fixture).textContent).toContain('目前密碼不正確');
    });

    it('keeps the session when the current password is wrong', () => {
      signIn(['Admin'], 'helen', '王小明');
      const before = sessionStorage.getItem(AUTH_PROFILE_KEY);
      const fixture = render();

      fillPasswordForm(fixture, { current: 'not-my-password' });
      submitPasswordForm(fixture);
      http.expectOne(CHANGE_PASSWORD_URL).flush('目前密碼不正確', {
        status: 400,
        statusText: 'Bad Request',
      });
      fixture.detectChanges();

      // The whole reason the API answers 400 and not 401 here: unauthorizedInterceptor would have
      // cleared this and redirected to /login, costing the user their session over a typo.
      expect(sessionStorage.getItem(AUTH_PROFILE_KEY)).toBe(before);
      expect(TestBed.inject(AuthService).isAuthenticated()).toBe(true);
    });

    it('falls back to a generic message when the failure has no readable body', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      fillPasswordForm(fixture);
      submitPasswordForm(fixture);
      // A network error puts a ProgressEvent on error.error, not a string — the user must not be
      // shown "[object Object]".
      http.expectOne(CHANGE_PASSWORD_URL).error(new ProgressEvent('error'));
      fixture.detectChanges();

      const text = el(fixture).textContent!;
      expect(text).toContain('變更密碼失敗');
      expect(text).not.toContain('[object');
    });

    // ---- After a successful change ----

    it('clears the boxes and keeps the session on success', () => {
      signIn(['Admin'], 'helen', '王小明');
      const before = sessionStorage.getItem(AUTH_PROFILE_KEY);
      const fixture = render();

      fillPasswordForm(fixture);
      submitPasswordForm(fixture);
      http.expectOne(CHANGE_PASSWORD_URL).flush(null, { status: 204, statusText: 'No Content' });
      fixture.detectChanges();

      // Nothing left on screen to shoulder-surf...
      expect(el(fixture).querySelector<HTMLInputElement>('#currentPassword')!.value).toBe('');
      expect(el(fixture).querySelector<HTMLInputElement>('#newPassword')!.value).toBe('');
      expect(el(fixture).querySelector<HTMLInputElement>('#confirmNewPassword')!.value).toBe('');
      // ...and the user stays signed in with the same token: it says who they are, not what their
      // password is, so changing the password does not invalidate it.
      expect(sessionStorage.getItem(AUTH_PROFILE_KEY)).toBe(before);
    });

    it('never writes a password into session storage', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      fillPasswordForm(fixture);
      submitPasswordForm(fixture);
      http.expectOne(CHANGE_PASSWORD_URL).flush(null, { status: 204, statusText: 'No Content' });
      fixture.detectChanges();

      // Session storage survives the tab and is readable by any script on the origin. Passwords do
      // not belong in it, and neither the request nor the response gives it anything to store.
      const everything = JSON.stringify(sessionStorage);
      expect(everything).not.toContain('correct-horse');
      expect(everything).not.toContain('Str0ng!pass');
    });

    it('leaves the rename form alone', () => {
      signIn(['Admin'], 'helen', '王小明');
      const fixture = render();

      // A half-typed password must not block a rename: the two forms fail independently.
      typeInto(fixture, '#currentPassword', 'correct-horse');
      type(fixture, '陳大文');
      submit(fixture);

      http.expectNone(CHANGE_PASSWORD_URL);
      http.expectOne(PROFILE_URL).flush({ userId: 'helen', userName: '陳大文' });
    });

    it('shows the policy as a hint before anything is typed', () => {
      // The rule is stated up front, not sprung on the user after a rejected attempt.
      signIn(['User'], 'helen');

      expect(el(render()).textContent).toContain(PASSWORD_POLICY_MESSAGE.split('\n')[0]);
    });
  });
});
