import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';
import { environment } from '@env';
import {
  AuthProfile,
  ChangePasswordRequest,
  LoginRequest,
  ProfileResponse,
  UpdateProfileRequest,
} from '@core/models/auth.model';
import { rolesFromToken } from '@core/utils/jwt.util';

/** Session-storage key holding the signed-in profile. */
export const AUTH_PROFILE_KEY = 'cms-auth-profile';

/**
 * The RoleId that gates the 系統管理 Admin nav group and the Admin-only actions inside it
 * (resetting another user's password, today).
 *
 * It lives beside `hasRole` rather than in `core/layout/shell` because lazy-loaded features need it
 * too, and importing it from the shell would drag the `Shell` component into their bundles.
 *
 * **Every use of this is cosmetic.** It reads a claim out of an unverified token to decide what to
 * render; it is not a boundary. `POST /api/appusers/{id}/reset-password` carries
 * `[Authorize(Roles = "Admin")]` and answers 403 regardless of what the client chose to show — that
 * is the control. This string must match the RoleId the server checks.
 */
export const ADMIN_ROLE = 'Admin';

/** The login endpoint — the one API call that must not carry a token or trigger a 401 redirect. */
export const LOGIN_URL = `${environment.apiBaseUrl}/Auth/login`;

/** The signed-in user's own profile. Unlike login this one *does* need the token. */
export const PROFILE_URL = `${environment.apiBaseUrl}/Auth/profile`;

/** The signed-in user's own password. Like the profile, the server takes the user from the token. */
export const CHANGE_PASSWORD_URL = `${environment.apiBaseUrl}/Auth/change-password`;

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);

  /**
   * Mirrors session storage for the templates. Session storage stays the source of truth — this
   * is seeded from it on construction so a page reload keeps the user signed in.
   */
  private readonly state = signal<AuthProfile | null>(readProfile());

  readonly profile = this.state.asReadonly();
  readonly userId = computed(() => this.state()?.userId ?? '');
  readonly userName = computed(() => this.state()?.userName ?? '');
  readonly roles = computed(() => rolesFromToken(this.state()?.accessToken));

  /** Read fresh from session storage, not from the signal — the interceptor and guard need the
   * stored value even in the same tick that another tab or a 401 cleared it. */
  get accessToken(): string | null {
    return readProfile()?.accessToken ?? null;
  }

  isAuthenticated(): boolean {
    return this.accessToken !== null;
  }

  hasRole(role: string): boolean {
    return this.roles().includes(role);
  }

  /** POST /api/Auth/login — stores the profile in session storage on success. */
  login(request: LoginRequest): Observable<AuthProfile> {
    return this.http
      .post<AuthProfile>(LOGIN_URL, request)
      .pipe(tap((profile) => this.store(profile)));
  }

  /**
   * PUT /api/Auth/profile — renames the signed-in user, then re-stores the profile so the shell
   * and a page reload both show the new name.
   *
   * Only `userName` moves. The stored `userId` and `accessToken` are carried over untouched: the
   * server decides who was renamed (from the token) and echoes it back, so there is no scenario
   * where this call should change which user the session belongs to. The token keeps its original
   * `userName` claim and that is fine — nothing reads it, `rolesFromToken` only pulls roles.
   */
  updateProfile(request: UpdateProfileRequest): Observable<ProfileResponse> {
    return this.http
      .put<ProfileResponse>(PROFILE_URL, request)
      .pipe(tap((response) => this.storeUserName(response.userName)));
  }

  /**
   * POST /api/Auth/change-password — changes the signed-in user's own password.
   *
   * Nothing is stored on success and nothing needs to be: the response has no body, and the session
   * is unaffected. The existing token stays valid — it says who the user is, not what their
   * password is — so the user is deliberately *not* signed out by changing it.
   *
   * Errors are left entirely to the caller. The API answers a wrong current password with **400**,
   * not 401, precisely so `unauthorizedInterceptor` does not clear the session and bounce a user to
   * /login for a typo; the 400 body is the message to show them.
   */
  changePassword(request: ChangePasswordRequest): Observable<void> {
    return this.http.post<void>(CHANGE_PASSWORD_URL, request);
  }

  /** Drops the session. Navigation is the caller's job — the 401 interceptor and the Logout
   * button want different redirects. */
  clearSession(): void {
    // Clears the whole of session storage, not just the profile: the list pages keep filter/sort/
    // page state and the promo board keeps a clipboard there, none of which should survive into
    // the next user's session on a shared machine.
    sessionStorage.clear();
    this.state.set(null);
  }

  private store(profile: AuthProfile): void {
    sessionStorage.setItem(AUTH_PROFILE_KEY, JSON.stringify(profile));
    this.state.set(profile);
  }

  /** Rewrites just the name on the stored profile, keeping the existing token. */
  private storeUserName(userName: string): void {
    // Re-read rather than spreading the signal: session storage is the source of truth, and a 401
    // may have cleared it since this request went out — in which case there is no session to write
    // a name back into, and re-storing one would resurrect a signed-out profile without a token.
    const current = readProfile();
    if (!current) return;

    this.store({ ...current, userName });
  }
}

function readProfile(): AuthProfile | null {
  const raw = sessionStorage.getItem(AUTH_PROFILE_KEY);
  if (!raw) return null;

  try {
    const profile = JSON.parse(raw) as AuthProfile;
    return profile?.accessToken ? profile : null;
  } catch {
    // Corrupted entry — treat as signed out rather than throwing on every read.
    return null;
  }
}
