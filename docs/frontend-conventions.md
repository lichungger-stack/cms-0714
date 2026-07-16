# Frontend conventions (CMS.NG)

The authority on frontend conventions — read this when adding or changing an Angular feature,
service, or component test. `CLAUDE.md` routes here; it does not summarise this.

- **Standalone components**, lazy-loaded via `loadComponent` in `app.routes.ts`.
  Route order: `/new` and `/:id/edit` **before** `/:id`.
- **Two top-level routes**: `login` (public, no chrome) and `''` (the `Shell`, `canActivate:
  [authGuard]`) — every feature is a **child** of the shell. `App` is a bare `<router-outlet/>`;
  the sidebar/header live in `@core/layout/shell`. Add a new feature under `children`, where the
  parent guard already protects it. See § "Auth".
- **Feature layout**: `features/{table-plural}/{table}-list|-detail|-form/`, each a 4-file
  component (`.ts/.html/.scss/.spec.ts`).
- **API base URL** comes from `src/environments/environment*.ts` (no dev-server proxy):
  `environment.development.ts` → `http://localhost:5000/api`, `environment.ts` → `/api`.
  Swapped by `angular.json` `fileReplacements` under the `development` configuration.
- **Path aliases** (`tsconfig.json`): `@env`, `@env/*`, `@core/*`, `@features/*`.
- **List page**: `p-table` (sortable/paginated) + `p-drawer` filter; persists filters/sort/page
  to `sessionStorage` under `{table}-list-filters | -sort | -page`. `p-select` in the drawer:
  `appendTo="body"`; tri-state bool filters use `{ label, value }` options (全部 / 是 / 否).
- **Form page**: Reactive Forms; `forkJoin` for parallel lookup calls on init; `p-multiselect`
  for N-N (`optionValue` = the FK key, `[maxSelectedLabels]="9999"`). String PK is editable on
  Add, disabled on Edit (`getRawValue()` on save so the disabled control is still submitted).
- **Service**: string PKs are `encodeURIComponent`-ed in `getById` / `delete` (and any per-id
  action endpoint, e.g. reset-password).
- **Dates**: use `core/utils/date.util.ts` `toIso`/`fromIso` (local components). Never
  `d.toISOString()` or `new Date('2026-01-01')` — this UTC+8 machine shifts both by a day. For a
  `datetime` from the API, append `'Z'` before formatting: `{{ (v + 'Z') | date:'…' }}` — Dapper
  returns `Kind = Unspecified`, so without the `'Z'` the UTC+8 machine shifts it.
- **Weeks**: Monday–Sunday week maths lives in `core/utils/week.util.ts` (same local-components
  rule). `getDay()` counts Sunday as 0, so a naive snap-to-Monday sends Sunday *forward* a week.
- **QR codes**: `core/utils/qr.util.ts` wraps the `qrcode` package — `toQrPngDataUrl(text)` and
  `courseShowUrl(pkid, courseId)`, with the render options exported as `QR_PNG_OPTIONS` so tests can
  reproduce the exact bytes (`qrcode` is deterministic: same text + options => same data URL).
  `toDataURL` is the **only** renderer used, so the `<img [src]>` and the download anchor's `href`
  share one data URL and the user downloads exactly what they see. `qrcode` is CommonJS — it is
  listed in `angular.json` `allowedCommonJsDependencies`, without which `ng build` warns. Importing
  it from a **lazy** route keeps it out of the initial bundle; that's why Course's QR barely moved
  it. Only Course uses this today (`docs/features.md`).
- **Sidebar**: add the entry under the right nav group in `app.ts` (`groups` signal) + `app.html`.
- **PrimeNG**: configured in `app.config.ts` via `providePrimeNG({ theme: { preset: Aura } })`,
  `provideAnimationsAsync()`, and `provideHttpClient(withFetch())`. Light mode is forced
  (`darkModeSelector: '.app-dark'`). `primeicons.css` is in `angular.json` styles.
- **Service tests** use `provideHttpClient()` + `provideHttpClientTesting()`; **component tests**
  mock the data service with a jasmine spy and provide `provideRouter([])` + `provideNoopAnimations()`.
- **Bundle budget**: the initial bundle is ~510 kB, over the 500 kB `maximumWarning`. `ng build`
  still exits 0 — expected, not a regression. See `docs/environment.md`.

## Auth

The signed-in session lives in **session storage** (per-tab, dies with the tab) under
`cms-auth-profile` — `{ userId, userName, accessToken }`, the API's whole login response. The
backend half is `docs/backend-conventions.md` § "Requiring a token".

- **Session storage is the source of truth**, not the signal. `AuthService.accessToken` re-reads
  storage on every call, which is why the interceptor and guard see a token stored moments earlier
  (or cleared by a 401) instead of a value cached at startup. The `state` signal only mirrors it for
  templates, seeded on construction so a page reload stays signed in.
- **Two interceptors, in order** (`app.config.ts`): `authInterceptor` attaches
  `Authorization: Bearer <token>` to requests whose URL starts with `environment.apiBaseUrl` (the
  prefix check keeps the token off any third-party host); `unauthorizedInterceptor` catches a 401,
  clears the session and redirects to `/login`, then **rethrows** so callers can still show their
  own error.
- **The login call is the one 401 that must not redirect** — there it means "wrong password", not
  "session expired". `unauthorizedInterceptor` skips `LOGIN_URL` for that reason; removing the check
  bounces the login page off itself and wipes the message the user needs.
- **`clearSession()` calls `sessionStorage.clear()`**, not `removeItem` — list filters/sort/page and
  the promo board's clipboard live there too and must not outlive the session on a shared machine.
  So anything you persist to session storage is discarded on logout by design.
- **My Profile (`/profile`) is the one page with no GET behind it.** `features/auth/profile/` shows
  the signed-in user's UserId (read-only), UserName (editable) and roles (display-only) — all of
  which the client already has, so it renders without an API call. Saving calls
  `AuthService.updateProfile({ userName })`, which PUTs to `/api/Auth/profile` and re-stores the
  profile, so the shell header and a page reload both pick up the new name. Only `userName` moves:
  the stored `userId` and `accessToken` are carried over untouched, and the response's `userId` is
  **not** written back — the session's identity is not something a response body gets to reassign.
  The write is skipped entirely if session storage was cleared mid-flight (a 401 racing the save),
  or it would resurrect a profile with no token. The **My Profile** link is the header user block in
  `core/layout/shell` (`a.topbar-user` → `/profile`), not a sidebar entry, and is ungated — it is
  your own page, so there is no role to gate it on. The request body carries no `userId` because the
  server reads it from the JWT (`docs/backend-conventions.md` § "The profile endpoint").
- **Change Password is a second, independent form on `/profile`** — not part of the rename. The two
  post to different endpoints and must fail independently (a half-typed password must not block a
  rename), and `<form>`s cannot nest, so it sits outside the one the toolbar's 儲存 button submits.
  It calls `AuthService.changePassword({ currentPassword, newPassword, confirmNewPassword })` and
  stores nothing on success: the response has no body and the session is untouched — the token says
  who you are, not what your password is, so **changing it does not sign you out**.
- **The complexity rule is mirrored client-side** in `core/utils/password-policy.util.ts`, a copy of
  `Infrastructure/PasswordPolicy.cs` kept so the form can refuse a weak password without a round
  trip — the same arrangement as `week.util.ts` ↔ `WeekRange.cs`, and the same obligation to agree.
  `PASSWORD_POLICY_MESSAGE` is byte-identical to the string the API returns as its 400 body, so the
  user reads the same sentence whichever side caught it; it carries a `\n` between its Chinese and
  English halves and is rendered with `white-space: pre-line`. Use `\p{Lu}`/`\p{Ll}`/`\p{Nd}`, not
  `[A-Z]`/`[a-z]`/`[0-9]` — .NET's `char.IsUpper`/`IsLower`/`IsDigit` are those Unicode categories,
  so an ASCII-only rule here would reject passwords the server accepts. **Nothing client-side is a
  boundary**: the API re-runs every one of these checks.
- **A wrong current password comes back 400, and that is what keeps the session alive.** The 401
  interceptor would have cleared session storage and bounced the user to `/login` for a typo — so
  the endpoint deliberately does not answer 401, and `changePassword` leaves error handling entirely
  to the caller. The form shows the 400's plain-text body (Angular hands a non-JSON *error* body
  back as a string even when the request asked for JSON), falling back to a generic message when
  the body is not a string — a network failure puts a `ProgressEvent` there.
- **The passwords never touch session storage** and the match check is a **group**-level validator:
  one on the confirm control alone would not re-run when the *new password* box is edited after
  confirming it, leaving a stale "matches" verdict.
- **Roles come from the token, never an API call.** `LoginResponse` has no `roles` property and must
  not grow one (the backend pins its shape at the type level). This is why My Profile can show roles
  with no round trip — and why they are display-only there: the token is a copy, not the source, and
  the endpoint behind the page cannot change roles anyway. `@core/utils/jwt.util` base64url-
  decodes the payload; `rolesFromToken` handles the claim being **absent / a bare string / an array**
  for 0 / 1 / n roles — JSON collapses a single repeated claim to a string, so a one-role user is the
  case a naive `.includes()` gets wrong. Decode UTF-8 properly: `userName` is Chinese here and raw
  `atob()` returns mojibake.
- **Nothing client-side verifies the token** — the key never leaves the server. The guard checks only
  that a token is *present*, so it is UX, not a security boundary; the API is what enforces access.
  The `Admin` nav group is hidden the same way — cosmetic, and the admin routes stay reachable by URL.
- **`ADMIN_ROLE` lives in `core/services/auth.service.ts`**, beside `hasRole`, not in
  `core/layout/shell` where it started: the AppUser pages need it too, and importing it from the
  shell would pull the `Shell` component into their lazy bundles. `shell.ts` re-exports it so
  existing importers still resolve. Its value must match the RoleId the server checks.
- **The reset-password button is Admin-gated on both AppUser pages** — the edit form and the detail
  page — via `auth.hasRole(ADMIN_ROLE)`. **This is cosmetic, and uniquely worth saying so**: it is
  the one gate with a real server-side counterpart. `POST /api/appusers/{id}/reset-password` carries
  `[Authorize(Roles = "Admin")]` and answers **403** regardless of what rendered, so the button is
  hidden because offering a non-Admin an action the server will refuse is bad UX — not because
  hiding it restricts anything. Hidden rather than disabled: there is nothing a non-Admin could do
  to earn it, so a greyed-out button would only advertise a dead end. The client sends **only the
  userId** and gets only a status back; the default password is read from SysConfig server-side and
  no password or hash crosses the wire in either direction. The 403 is deliberately not a 401 — the
  interceptor would otherwise sign a non-Admin out for clicking it (`docs/backend-conventions.md`
  § "Requiring a token").
- **`returnUrl`**: the guard records the attempted URL, `Login` replays it, and rejects anything not
  starting with a single `/` so it can't be turned into an open redirect.
- **Tests** use `@core/testing/fake-jwt` — a real base64url payload with a dummy signature, which
  exercises every client path since none of them check signatures. Seed a session by writing
  `AUTH_PROFILE_KEY` into `sessionStorage` and **clear it in `beforeEach`/`afterEach`**: it leaks
  between specs otherwise.

## FeaturedPromoItem breaks the triple — deliberately

It is the one feature that is **not** list/detail/form. It's a board (centre tabs → week →
7 days × 3 slots), so it has a **single** route (`/featured-promo-items`), no detail or form
pages, and edits inline via `featured-promo-item-form` — an `input()`/`output()` child component,
not routed. Copy/Paste is a client-side `sessionStorage` clipboard with no endpoint behind it.

Don't "fix" it toward the standard layout. The annotated screenshots in
`spec/custom/FeaturedPromoItem/` are the spec, and the prose alone under-specifies the layout —
read the images. Reordering calls `POST /{id}/move-up|move-down` (see
`docs/backend-conventions.md`).
