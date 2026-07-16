import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import {
  AUTH_PROFILE_KEY,
  AuthService,
  CHANGE_PASSWORD_URL,
  LOGIN_URL,
  PROFILE_URL,
} from './auth.service';
import { AuthProfile } from '@core/models/auth.model';
import { fakeJwtWithRoles } from '@core/testing/fake-jwt';
import { environment } from '@env';

describe('AuthService', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;

  const token = fakeJwtWithRoles(['Admin', 'Editor']);
  const profile: AuthProfile = { userId: 'helen', userName: '王小明', accessToken: token };

  function configure(): void {
    TestBed.configureTestingModule({
      providers: [AuthService, provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  }

  beforeEach(() => {
    sessionStorage.clear();
    configure();
  });

  afterEach(() => {
    httpMock.verify();
    sessionStorage.clear();
  });

  it('login posts the credentials to /Auth/login', () => {
    service.login({ userId: 'helen', password: 'pw' }).subscribe();

    const req = httpMock.expectOne(LOGIN_URL);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ userId: 'helen', password: 'pw' });
    expect(LOGIN_URL).toBe(`${environment.apiBaseUrl}/Auth/login`);
    req.flush(profile);
  });

  it('login stores the profile in session storage — not local storage', () => {
    service.login({ userId: 'helen', password: 'pw' }).subscribe();
    httpMock.expectOne(LOGIN_URL).flush(profile);

    expect(JSON.parse(sessionStorage.getItem(AUTH_PROFILE_KEY)!)).toEqual(profile);
    expect(localStorage.getItem(AUTH_PROFILE_KEY)).toBeNull();
  });

  it('exposes the token, name and roles once signed in', () => {
    service.login({ userId: 'helen', password: 'pw' }).subscribe();
    httpMock.expectOne(LOGIN_URL).flush(profile);

    expect(service.isAuthenticated()).toBeTrue();
    expect(service.accessToken).toBe(token);
    expect(service.userName()).toBe('王小明');
    expect(service.roles()).toEqual(['Admin', 'Editor']);
    expect(service.hasRole('Admin')).toBeTrue();
    expect(service.hasRole('Nope')).toBeFalse();
  });

  it('reads roles from the token, not from a separate API call', () => {
    service.login({ userId: 'helen', password: 'pw' }).subscribe();
    httpMock.expectOne(LOGIN_URL).flush(profile);

    expect(service.roles()).toEqual(['Admin', 'Editor']);
    // httpMock.verify() in afterEach fails if anything else was requested — that is the assertion.
  });

  it('is signed out before any login', () => {
    expect(service.isAuthenticated()).toBeFalse();
    expect(service.accessToken).toBeNull();
    expect(service.roles()).toEqual([]);
  });

  it('clearSession empties session storage and signs the user out', () => {
    service.login({ userId: 'helen', password: 'pw' }).subscribe();
    httpMock.expectOne(LOGIN_URL).flush(profile);
    sessionStorage.setItem('app-role-list-filters', '{"keyword":"x"}');

    service.clearSession();

    expect(service.isAuthenticated()).toBeFalse();
    expect(service.profile()).toBeNull();
    expect(sessionStorage.getItem(AUTH_PROFILE_KEY)).toBeNull();
    // The whole store goes, not just the profile: list filters must not outlive the session.
    expect(sessionStorage.getItem('app-role-list-filters')).toBeNull();
  });

  it('a failed login stores nothing', () => {
    service.login({ userId: 'helen', password: 'wrong' }).subscribe({ error: () => {} });
    httpMock.expectOne(LOGIN_URL).flush('Invalid credentials.', { status: 401, statusText: 'Unauthorized' });

    expect(sessionStorage.getItem(AUTH_PROFILE_KEY)).toBeNull();
    expect(service.isAuthenticated()).toBeFalse();
  });

  it('restores an existing session on construction, so a page reload stays signed in', () => {
    sessionStorage.setItem(AUTH_PROFILE_KEY, JSON.stringify(profile));
    TestBed.resetTestingModule();
    configure();

    expect(service.isAuthenticated()).toBeTrue();
    expect(service.userName()).toBe('王小明');
  });

  it('treats a corrupted session entry as signed out', () => {
    sessionStorage.setItem(AUTH_PROFILE_KEY, '{not json');
    TestBed.resetTestingModule();
    configure();

    expect(service.isAuthenticated()).toBeFalse();
    expect(service.roles()).toEqual([]);
  });

  // ---- updateProfile ----

  it('updateProfile puts only the userName to /Auth/profile', () => {
    sessionStorage.setItem(AUTH_PROFILE_KEY, JSON.stringify(profile));
    TestBed.resetTestingModule();
    configure();

    service.updateProfile({ userName: '陳大文' }).subscribe();

    const req = httpMock.expectOne(PROFILE_URL);
    expect(req.request.method).toBe('PUT');
    // No userId on the wire: the server reads it from the token, so sending one would only
    // suggest the client gets a say in whose profile this is.
    expect(req.request.body).toEqual({ userName: '陳大文' });
    expect(PROFILE_URL).toBe(`${environment.apiBaseUrl}/Auth/profile`);
    req.flush({ userId: 'helen', userName: '陳大文' });
  });

  it('updateProfile keeps the token and userId while swapping the name', () => {
    sessionStorage.setItem(AUTH_PROFILE_KEY, JSON.stringify(profile));
    TestBed.resetTestingModule();
    configure();

    service.updateProfile({ userName: '陳大文' }).subscribe();
    httpMock.expectOne(PROFILE_URL).flush({ userId: 'helen', userName: '陳大文' });

    expect(service.userName()).toBe('陳大文');
    expect(service.userId()).toBe('helen');
    // The session must stay usable: a rename is not a re-login, and the old token is still valid.
    expect(service.accessToken).toBe(token);
    expect(JSON.parse(sessionStorage.getItem(AUTH_PROFILE_KEY)!)).toEqual({
      userId: 'helen',
      userName: '陳大文',
      accessToken: token,
    });
  });

  it('updateProfile ignores a userId the server echoes back, keeping the stored one', () => {
    // Defence in depth against a confused/hostile response: the session's identity is not
    // something a response body gets to reassign, or a rename could hand the tab another user's
    // id while still holding this user's token.
    sessionStorage.setItem(AUTH_PROFILE_KEY, JSON.stringify(profile));
    TestBed.resetTestingModule();
    configure();

    service.updateProfile({ userName: '陳大文' }).subscribe();
    httpMock.expectOne(PROFILE_URL).flush({ userId: 'someone-else', userName: '陳大文' });

    expect(service.userId()).toBe('helen');
  });

  it('updateProfile does not resurrect a session that a 401 cleared mid-flight', () => {
    sessionStorage.setItem(AUTH_PROFILE_KEY, JSON.stringify(profile));
    TestBed.resetTestingModule();
    configure();

    service.updateProfile({ userName: '陳大文' }).subscribe();
    // Another request 401s while this one is in the air — unauthorizedInterceptor wipes the session.
    service.clearSession();
    httpMock.expectOne(PROFILE_URL).flush({ userId: 'helen', userName: '陳大文' });

    // Writing the name back now would leave a profile with no token: signed out, but not.
    expect(sessionStorage.getItem(AUTH_PROFILE_KEY)).toBeNull();
    expect(service.isAuthenticated()).toBeFalse();
  });

  it('updateProfile surfaces a failure without touching the stored name', () => {
    sessionStorage.setItem(AUTH_PROFILE_KEY, JSON.stringify(profile));
    TestBed.resetTestingModule();
    configure();

    let errored = false;
    service.updateProfile({ userName: '' }).subscribe({ error: () => (errored = true) });
    httpMock
      .expectOne(PROFILE_URL)
      .flush('UserName is required.', { status: 400, statusText: 'Bad Request' });

    expect(errored).toBeTrue();
    expect(service.userName()).toBe('王小明');
  });

  // ---- changePassword ----

  it('changePassword posts the three passwords to /Auth/change-password', () => {
    service
      .changePassword({
        currentPassword: 'old',
        newPassword: 'Str0ng!pass',
        confirmNewPassword: 'Str0ng!pass',
      })
      .subscribe();

    const req = httpMock.expectOne(CHANGE_PASSWORD_URL);
    expect(req.request.method).toBe('POST');
    // No userId — the server reads it from the JWT. No hash — the client never hashes.
    expect(req.request.body).toEqual({
      currentPassword: 'old',
      newPassword: 'Str0ng!pass',
      confirmNewPassword: 'Str0ng!pass',
    });
    expect(CHANGE_PASSWORD_URL).toBe(`${environment.apiBaseUrl}/Auth/change-password`);
    req.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('changePassword leaves the session exactly as it was', () => {
    sessionStorage.setItem(AUTH_PROFILE_KEY, JSON.stringify(profile));
    TestBed.resetTestingModule();
    configure();

    service
      .changePassword({
        currentPassword: 'old',
        newPassword: 'Str0ng!pass',
        confirmNewPassword: 'Str0ng!pass',
      })
      .subscribe();
    httpMock.expectOne(CHANGE_PASSWORD_URL).flush(null, { status: 204, statusText: 'No Content' });

    // The response has no body and the token is unaffected by a password change, so there is
    // nothing to re-store — and the user stays signed in. Storing here could only ever be wrong.
    expect(JSON.parse(sessionStorage.getItem(AUTH_PROFILE_KEY)!)).toEqual(profile);
    expect(service.isAuthenticated()).toBeTrue();
  });

  it('changePassword rethrows a 400 without clearing the session', () => {
    sessionStorage.setItem(AUTH_PROFILE_KEY, JSON.stringify(profile));
    TestBed.resetTestingModule();
    configure();

    // Collected rather than assigned to a `let`: TypeScript narrows a callback-assigned variable to
    // its initial type and rejects the comparison below.
    const errors: string[] = [];
    service
      .changePassword({
        currentPassword: 'wrong',
        newPassword: 'Str0ng!pass',
        confirmNewPassword: 'Str0ng!pass',
      })
      .subscribe({ error: (e: { error: string }) => errors.push(e.error) });
    httpMock
      .expectOne(CHANGE_PASSWORD_URL)
      .flush('目前密碼不正確', { status: 400, statusText: 'Bad Request' });

    // The caller gets the server's reason to display, and the session survives — which is the
    // entire reason the API answers 400 here rather than 401.
    expect(errors).toEqual(['目前密碼不正確']);
    expect(service.isAuthenticated()).toBeTrue();
  });

  it('never stores a password anywhere', () => {
    sessionStorage.setItem(AUTH_PROFILE_KEY, JSON.stringify(profile));
    TestBed.resetTestingModule();
    configure();

    service
      .changePassword({
        currentPassword: 'correct-horse',
        newPassword: 'Str0ng!pass',
        confirmNewPassword: 'Str0ng!pass',
      })
      .subscribe();
    httpMock.expectOne(CHANGE_PASSWORD_URL).flush(null, { status: 204, statusText: 'No Content' });

    // Both storages are readable by any script on the origin; a password in either outlives the
    // request that needed it for no benefit at all.
    expect(JSON.stringify(sessionStorage)).not.toContain('correct-horse');
    expect(JSON.stringify(sessionStorage)).not.toContain('Str0ng!pass');
    expect(JSON.stringify(localStorage)).not.toContain('Str0ng!pass');
  });
});
