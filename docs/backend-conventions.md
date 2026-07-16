# Backend conventions (CMS.API)

The authority on backend conventions — read this when adding or changing a repository,
controller, model, or backend test. `CLAUDE.md` routes here; it does not summarise this.

- **Structure**: `Models/`, `Repositories/` (`I{X}Repository` + `{X}Repository`),
  `Controllers/`, `Infrastructure/` (`IDbConnectionFactory` / `SqlConnectionFactory`).
- **Dapper only** — no EF. Repositories open one connection per operation via the factory;
  writes with N-N relations use a transaction.
- **Connection string** `CMS` (in `appsettings.json`):
  `Server=.\SQLEXPRESS;Database=CMS;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False`
- **CORS**: any `localhost` origin (see `Program.cs`).
- **Routes**: `/api/{slug}`; standard six endpoints
  (`GET` all, `POST /query`, `GET /{id}`, `POST`, `PUT` with key in body, `DELETE /{id}`)
  plus `GET /api/lookups/{kebab-plural}` for FK/N-N option lists.
  The controller `{slug}` is **not** mechanically derived from the table name — it is set per
  entity and is inconsistent today: `approles`, `appusers`, `partners`, `course-groups`,
  `publishstatuses`, `courses`, `featured-promo-items`. Angular routes and lookup slugs are
  consistently kebab-case (`app-roles`, `app-users`, `publish-statuses`, `course-groups`,
  `courses`, …). When wiring the client, match the exact controller `[Route]`.
- **Beyond the six**: FeaturedPromoItem adds `POST /{id}/move-up` and `POST /{id}/move-down`
  (see "Reordering under a UNIQUE constraint" below); AppUser adds
  `POST /{id}/reset-password` — **the one endpoint restricted by role**
  (`[Authorize(Roles = "Admin")]`, 403 otherwise; see "Requiring a token"). Both are per-id action
  endpoints.
- **Lookups are full slim lists** — `GET /api/lookups/{app-users | app-roles | publish-statuses |
  partners | course-groups | certifications | job-categories | training-centers | promo-codes}`.
  The one exception is `promo-codes?term=`, the only *search* lookup: `Promotion2` is unbounded,
  so it filters `LIKE` server-side and caps at `TOP 20`. Add a term only when the table has no
  natural ceiling; otherwise follow the full-list default.
- **String PK tables**: route param is `{id}` (no `:int`); the client encodes it with
  `encodeURIComponent`. `PUT` carries the key in the body and treats it as immutable.
- **PK patterns** (three in the codebase): (1) *string PK* — see AppRole / AppUser; (2) *IDENTITY int PK*
  (`smallint pkid`, or `int pkid` for Course) — server-assigned, `pkid` ignored on POST and
  immutable on PUT, delete returns 409 on FK 547 (Partner, CourseGroup, Course); (3)
  *user-supplied numeric PK* (`tinyint pkid`) — editable on Add with a duplicate-key **409**
  check, immutable on Edit (PublishStatus). The route param binds directly to the CLR type
  (`short`/`byte`/`int`), so no `:int` route constraint is needed.
- **N-N sync**: delete-then-reinsert the junction rows inside the create/update transaction.
  When the junction keys on an IDENTITY pkid (Course), sync *after* `SCOPE_IDENTITY()` returns it.
  When it keys on a string PK (AppRole/AppUser via `AppUserRole`), the key is already known, so
  sync can run right after the INSERT.
- **`nchar(n)` columns**: `RTRIM()` in every SELECT — currently only `Certification.Title`, in the
  certifications lookup (it is also nullable, so `RTRIM(ISNULL(Title, ''))`).
- **`date`→`DateOnly`**: `Infrastructure/DateOnlyTypeHandler.cs` is registered in `Program.cs`
  (first needed by `Course.ScheduleOn/ScheduleOff`); Dapper registers the `DateOnly?` variant
  automatically, which the Course date-range filters rely on. `time`→`TimeOnly` has no handler
  yet — add one the same way when a `time` column first appears.
- **`datetime`→`DateTime`**: Dapper returns it with `Kind = Unspecified` (no timezone suffix).
  The client must append `'Z'` before parsing (see `docs/frontend-conventions.md`).
- **Weeks snap server-side**: `Infrastructure/WeekRange.cs` is Monday–Sunday week arithmetic for
  the FeaturedPromoItem board. `POST /api/featured-promo-items/query` snaps an incoming `WeekStart`
  to its Monday via `StartOfWeek` **before** hitting the repo, so any mid-week date returns that
  whole week. `DayOfWeek` counts Sunday as 0, so the shift rotates it to Monday = 0 — a naive snap
  sends Sunday *forward* a week. The client keeps its own copy of this rule in
  `core/utils/week.util.ts`; the two must agree. `EndOfWeek` is currently **unused** — it exists
  for symmetry, so don't read a call site into it.
- **Dates on the wire**: a `DateOnly` serializes as `'yyyy-MM-dd'`. Convert with
  `core/utils/date.util.ts` (`toIso`/`fromIso`) — both use **local** components. Never
  `d.toISOString()` or `new Date('2026-01-01')`; on this UTC+8 machine both shift by a day.
- **Tests**: controller unit tests with a mocked `I{X}Repository` (Moq) — they run without a
  database, covering list/filter/view/add/edit plus the 404 and 400 paths. Only *one* of the two
  409 paths is reachable this way — see "Two kinds of 409" below. What each suite does and does
  **not** prove — and why a green run proves less than it looks: `docs/testing.md`.
- **No RowAudit** — this project has no audit-logging infrastructure. `spec/sample1|2.spec.md`
  reference a RowAudit/RowAuditWriter from a *different* codebase; do not add audit calls.
- **Server-managed / secret columns** — a column the client must never see or set (first case:
  `AppUser.PasswordHash`) is excluded from `{X}` (response), `{X}Request`, and every Angular
  model; it is never in a SELECT list. Set it server-side on CREATE, leave it out of the UPDATE
  statement, and change it only through a dedicated endpoint. The AppUser default password is read
  from `SysConfig` (row `configKey = 'appConfig'`, a JSON blob → `defaultPassword`) and stored as
  lowercase-hex SHA-256; `POST /api/appusers/{id}/reset-password` (**Admin only**) re-applies it.
  Read at reset time and never cached — an operator editing SysConfig expects the next reset to use
  the new value. The JSON-to-hash half is `AppUserRepository.DefaultPasswordHashFrom`, deliberately
  split from the SQL and `internal` (via `InternalsVisibleTo` in `CMS.API.csproj`) so
  `AppUserDefaultPasswordTests` can pin it as a pure function. It hashes through
  `PasswordHasher.Sha256Hex`, never its own SHA-256, so a reset and a login cannot disagree on the
  stored form; and it is **not** subject to `PasswordPolicy` — the default is an operator's choice,
  and refusing a weak one would strand the user with no password they know. Full rules:
  `docs/features.md` and `spec/auth/AppUser.md`.

## Login & JWT (`POST /api/Auth/login`)

The one controller that is not an entity CRUD surface. `login` takes `{ userId, password }` and
returns `{ userId, userName, accessToken }` — never `PasswordHash`. (Its sibling
`PUT /api/Auth/profile` is the *authenticated* half — see "The profile endpoint" below.)

- **All three credential checks happen in one SQL predicate** (`UserId = @userId AND IsActive = 1
  AND PasswordHash = @passwordHash`), so `PasswordHash` is *compared* in the database and never
  selected — same rule as the server-managed-column convention above. A miss on any check yields
  no row, so `ValidateCredentialsAsync` returns a single undifferentiated `null` and the endpoint
  answers one generic 401. **Don't add a "user not found" branch**: distinguishing the causes turns
  the endpoint into an oracle for probing which user ids exist. Blank input short-circuits to the
  same 401 rather than a 400, for the same reason.
- **`Infrastructure/PasswordHasher.Sha256Hex` is the single hashing rule** (SHA-256 of the UTF-8
  bytes, lowercase hex), shared by login and the AppUser default-password/reset flow. They must
  agree byte-for-byte — two copies drifting apart would reject correct passwords. Don't inline a
  second SHA-256 anywhere.
- **The signing secret is `symmetricSecurityKey`** from the SysConfig `appConfig` JSON blob (the
  same row as `defaultPassword`), read at runtime by `AuthRepository.GetSigningKeyAsync` — never
  hard-coded, never in `appsettings.json`. It is **exactly 32 bytes**, which is precisely the HS256
  minimum: shorten it and every login dies with `IDX10653`. `JwtTokenFactory` guards the length and
  reports only the size, never the key.
- **Claims are written verbatim** — `JwtTokenFactory` builds `JwtSecurityToken` directly rather than
  via `SecurityTokenDescriptor`, so there is no outbound short-name remapping to reason about. The
  payload carries `sub`, `jti`, `userId`, `userName`, and one `role` per RoleId from AppUserRole.
  Consequence: `role` is **not** the .NET `ClaimTypes.Role` URI, which is why the validation side
  sets both `RoleClaimType` and `MapInboundClaims = false` (see "Requiring a token" below).
- **Lifetime is 24 hours** (`JwtTokenFactory.TokenLifetimeHours`). No issuer/audience is set, so
  validation runs with `ValidateIssuer`/`ValidateAudience` **off** — turning either on without also
  issuing them rejects every token the API itself minted.
- The JWT payload is base64, **not encrypted** — anything put in a claim is readable by the client.

## The profile endpoint (`PUT /api/Auth/profile`)

The signed-in user renaming themselves. Takes `{ userName }`, returns `{ userId, userName }`, and
requires a token like everything else — `AuthController` is *not* an anonymous controller, only
`Login` is an anonymous action (see "Requiring a token").

- **The identity comes from the JWT, never the body.** The row to update is
  `User.FindFirstValue(JwtTokenFactory.UserIdClaimType)`. This is the whole security property: a
  UserId on the wire would let any signed-in user rename anyone.
- **`UpdateProfileRequest` has exactly one property, and must keep having one.** No `UserId`, no
  `Roles`. Leaving them off the type means a hostile body (`{"userId":"someone-else",…}`) cannot
  express the attack at all — the extra JSON is silently discarded by the deserializer — rather than
  relying on the controller to remember not to read it. `UpdateProfileRequest_has_no_userid_or_role_property_at_all`
  pins it at the type level; `AuthorizationTests.Profile_ignores_a_userid_in_the_request_body` sends
  the hostile JSON through the real pipeline and proves the token wins.
- **`UserName` is the whole SET clause** — `PasswordHash`/`IsActive` stay out of it (the
  server-managed-column rule) and roles live in `AppUserRole`, which the statement cannot reach. So
  this endpoint is structurally incapable of privilege escalation.
- **Required and trimmed**: blank/whitespace → 400 before the repo is touched, so a name of spaces
  can't wipe the stored one. The trimmed value is echoed back, so the client stores what the row
  actually holds. Unlike login, the 400 leaks nothing — the caller is asking about themselves.
- **No new token.** The `userName` claim in the existing token goes stale on a rename and that is
  deliberate: nothing reads it (the client shows the stored name; `jwt.util` decodes only roles).
  Re-minting here would put a non-credential endpoint on the token-issuing path and restart the 24 h
  window on every save. If a claim consumer for `userName` ever appears, this is the decision to revisit.
- A 404 means a valid token outlived its user (row deleted since issue) — the only way to miss.

## Changing your own password (`POST /api/Auth/change-password`)

The profile endpoint's higher-stakes sibling: same shape (identity from the JWT, body cannot name a
user), different failure rules. Takes `{ currentPassword, newPassword, confirmNewPassword }` and
answers **204 with no body**. Backed by the Change Password card on `/profile`
(`docs/frontend-conventions.md` § "Auth").

- **A wrong current password is 400, not 401 — this is load-bearing, not style.** Angular's
  `unauthorizedInterceptor` treats any 401 outside the login call as an expired session: it clears
  session storage and redirects to `/login`. A 401 here would sign the user out for a typo, on the
  one page where the token provably authenticated. The token was fine; the *body* was wrong. Both
  `AuthControllerTests` and `AuthorizationTests` pin `..._with_400_not_401`.
- **Three checks, in this order**: current password → complexity → confirmation. Order is
  deliberate — the first thing a caller is told is what actually blocks them — and nothing is
  written until all three pass. Unlike login there is no oracle to protect (the caller is asking
  about their own account), so the messages are specific and bilingual.
- **The current password rides into the UPDATE's WHERE clause** even though `VerifyPasswordAsync`
  already checked it. That is what makes check-and-write one atomic statement: a password changed in
  the gap cannot be clobbered. `false` from `ChangePasswordAsync` therefore means "lost the race",
  not "check skipped" — don't "simplify" the predicate away.
- **`IsActive = 1` is in both predicates**, matching login: an account that cannot log in should not
  have its credentials rewritten by a token issued before it was deactivated.
- **Complexity lives in `Infrastructure/PasswordPolicy`** — length >= 8 and >= 3 of the 4 classes
  (upper/lower/digit/symbol), with "symbol" defined as *the complement of the other three* so the
  classes partition the character set and nothing typeable goes uncounted. It applies to this
  endpoint **only**: login must keep accepting whatever the stored hash was made from, and the
  SysConfig `defaultPassword` is an operator's choice, not a caller's. Applying it to either would
  lock people out rather than ask them to pick a better password.
- **`PasswordPolicy.ViolationMessage` is returned verbatim as the 400 body** and the client has a
  byte-identical copy in `core/utils/password-policy.util.ts` (the `WeekRange` ↔ `week.util.ts`
  arrangement). The user must read the same sentence whichever side caught it, so both suites pin
  the literal. The client rule uses Unicode property escapes (`\p{Lu}`/`\p{Ll}`/`\p{Nd}`) because
  .NET's `char.IsUpper`/`IsLower`/`IsDigit` are those categories — an ASCII-only client rule would
  reject passwords the server accepts.
- **No new token, and the old one keeps working.** Same reasoning as the profile endpoint. The
  corollary is real: a token stolen before the change survives it. Revoking it would need
  server-side token state (a per-user not-valid-before stamp, which `PasswordUpdatedTime` could
  feed) — a stateless JWT cannot be recalled, and this API has no such state today.
- **Tests**: `PasswordPolicyTests` (the complexity table — a pure function, so this is the rule's
  real net), `PasswordHasherTests` (published SHA-256 vectors, incl. UTF-8 of CJK),
  `AuthControllerTests` (the endpoint's decisions: order, nothing-written-on-failure, token-names-
  the-row), `AuthorizationTests` (401 without a token, hostile `userId` in the body, the bilingual
  message surviving the wire).

## Requiring a token (`Program.cs`)

Every endpoint needs a valid Bearer token except `POST /api/Auth/login`, which would otherwise be
unreachable — there'd be no way to get a token in the first place.

- **A fallback policy, not a global `AuthorizeFilter`**: `options.FallbackPolicy = …
  RequireAuthenticatedUser()`. The fallback applies only to endpoints carrying no authorization
  metadata of their own, which is exactly what lets `[AllowAnonymous]` on `Login` win. A
  global filter would ignore it. The upshot is that **a new controller is protected by default** —
  `AuthorizationTests.Every_non_auth_controller_is_protected` fails the moment one opts out.
- **`[AllowAnonymous]` goes on the `Login` action, never on `AuthController`.** This is a live
  footgun, not a style point: AllowAnonymous *anywhere* in an endpoint's metadata wins outright —
  the middleware short-circuits on the first `IAllowAnonymous` it finds and never evaluates the
  policy. A class-level attribute therefore makes `UpdateProfile` **public despite its own
  `[Authorize]`**, which is silently ignored. There is no attribute precedence to rely on and no
  compile error to catch it. Verified against this exact wiring: with the attribute on the class,
  an `[Authorize]` action answers **200 with no token**; with it on the action alone, its protected
  sibling answers 401. `AuthorizationTests.Profile_requires_a_token` is the regression net — and it
  has to be an integration test, since a controller unit test cannot see middleware at all.
- **`UseAuthentication()`/`UseAuthorization()` go after `UseCors`** — a 401 must still carry CORS
  headers, or the browser hands Angular an opaque cross-origin error instead of the status, and the
  401 interceptor never fires.
- **Validation reuses the issuing key.** `Infrastructure/SigningKeyProvider` resolves the SysConfig
  `symmetricSecurityKey` through the same `AuthRepository.GetSigningKeyAsync` that login signs with,
  so the two can't drift onto different secrets. It is wired in as an `IssuerSigningKeyResolver`
  rather than a startup `IssuerSigningKey` on purpose: reading SysConfig eagerly at startup would
  make the whole API fail to boot whenever SQL Server is down. The key is fetched on the first token
  that needs validating and cached for the process lifetime — **a rotated key needs a restart**.
  The `Lazy` uses `LazyThreadSafetyMode.PublicationOnly` so a failed read isn't memoised forever;
  don't "tidy" it to the default, which caches the exception and bricks auth until restart.
- **`MapInboundClaims = false` + `RoleClaimType`/`NameClaimType`** — claims are written verbatim on
  the way out (above), so the default inbound map would rewrite `role` to the `ClaimTypes.Role` URI
  and silently break any `[Authorize(Roles = …)]`.
- **Admin is enforced server-side in exactly one place**: `POST /api/appusers/{id}/reset-password`
  carries `[Authorize(Roles = "Admin")]` and answers **403** to any other signed-in caller. It is
  the only real role boundary in the API — everywhere else the fallback policy still means "any
  authenticated user", so Angular hiding the 系統管理 Admin nav group remains menu cosmetics and a
  non-Admin can call `/api/approles` directly. Add the attribute the same way if another endpoint
  ever needs a real boundary; the `RoleClaimType` wiring above is what makes it work.
- **403, not 401, for a role failure** — and that is load-bearing on the client, the same way
  change-password's 400 is. Angular's `unauthorizedInterceptor` treats any non-login 401 as an
  expired session: it clears session storage and redirects to `/login`. A 401 for a role miss would
  sign a merely-underprivileged user out of the app. `[Authorize(Roles = …)]` gives 403 to an
  authenticated caller by default, so this comes for free — but don't "helpfully" convert it.
- **The role check runs before the endpoint does.** A non-Admin gets 403 whether or not the target
  user exists, so the endpoint is not a probe for which user ids exist, and the reset provably never
  runs — `AuthorizationTests.ResetPassword_returns_403_for_a_signed_in_non_admin` asserts the
  repository was never called, not merely that the status was 403.
- **Swagger UI sends the token** via the `Bearer` security definition in `AddSwaggerGen`; without it
  every endpoint but login reads as broken from `/swagger`.
- **Tests**: `AuthorizationTests` — the only test class that boots the real app
  (`WebApplicationFactory<Program>`), because middleware is invisible to a controller unit test. It
  still touches no database: `ConfigureWebHost` swaps in mocked repositories, including the
  `IAuthRepository` that feeds `SigningKeyProvider`.

### Smoke-testing login without destroying the only password

The live DB has exactly one user and **nobody knows its password** (only the hash is stored, and
it is not the SysConfig default — see `docs/features.md`). So a login smoke test needs a password
you know, and the obvious route — call `reset-password` and carry on — silently leaves the real
account on the default password forever. Back the credential up **inside SQL Server** instead, so
the hash is never printed to a console or written to disk:

```sql
SELECT UserId, PasswordHash, PasswordUpdatedTime, IsActive
INTO dbo.zz_pwd_backup FROM AppUser WHERE UserId = '<id>';   -- before
```
```sql
UPDATE u SET u.PasswordHash = b.PasswordHash,                 -- after
             u.PasswordUpdatedTime = b.PasswordUpdatedTime,
             u.IsActive = b.IsActive
FROM AppUser u INNER JOIN dbo.zz_pwd_backup b ON b.UserId = u.UserId;
DROP TABLE dbo.zz_pwd_backup;
```

Between the two: set the password to one you know, log in, and flip `IsActive` in SQL for the
inactive case. Verify the restore with a `PasswordHash = b.PasswordHash` comparison before dropping
the table — and mind the two POST footguns in `docs/environment.md` when scripting it.

**Set that password in SQL, not through `reset-password`** — that route is now a deadlock, and this
section told you to take it until 2026-07-16. Gating the endpoint with `[Authorize(Roles =
"Admin")]` closed the loop it depended on: the endpoint needs an Admin token, a token needs a login,
and a login needs the very password you came here to create. Hash it the way `PasswordHasher` does
(SHA-256 of the **UTF-8** bytes, lowercase hex) — note `HASHBYTES` on an `nvarchar` hashes UTF-16LE
and will silently disagree, so convert first, and keep the password ASCII where `varchar` bytes and
UTF-8 bytes coincide:

```sql
UPDATE AppUser
SET PasswordHash = LOWER(CONVERT(varchar(64),
        HASHBYTES('SHA2_256', CONVERT(varbinary(max), CONVERT(varchar(200), '<known password>'))), 2))
WHERE UserId = '<id>';
```

`PasswordPolicy` is not in the way here — it guards change-password only, so any string works.

### Smoke-test status

Verified once against the live DB (2026-07-15) end-to-end over HTTP: valid login → 200 with roles
`Admin,User` and a 24.0 h expiry; wrong password → 401; unknown user → 401; and — the check the
unit tests cannot make — a **correct** password against an `IsActive = 0` user → 401, with 200
returning after reactivation, isolating `IsActive` as the cause. Point-in-time, not a regression
net: re-run it when you touch `AuthRepository`.

`AuthRepository.UpdateUserNameAsync`'s SQL was smoke-tested against the live DB (2026-07-15), but
**at the SQL layer only, not over HTTP** — driving the endpoint needs a token, which needs the
password dance above. Run inside a `BEGIN TRAN … ROLLBACK` so the live row was never actually
changed: the UPDATE matched exactly 1 row, the new `UserName` read back (CJK intact), `IsActive` and
`PasswordHash` were untouched, and the rollback restored the original name. What that does *not*
cover: the claim-to-SQL path, which only `AuthorizationTests` exercises (with a mocked repo). Reuse
the transaction trick for any future write smoke test — it needs no backup table and cannot leave
the row dirty.

`AuthRepository`'s **change-password** SQL was smoke-tested against the live DB (2026-07-15), at the
SQL layer only — like the profile rename, and for the same reason: driving the endpoint needs a
token, which needs the password dance above. Run inside `BEGIN TRAN … ROLLBACK`, which also made it
safe to set the row to a *known* password first and exercise the real predicates against it — the
one thing the transaction trick buys here that a read-only check could not. 14/14: the verify
predicate accepted the right password and refused a wrong one, an unknown user and a deactivated
one; the UPDATE with a wrong current hash affected **0 rows and left the stored hash alone**; with
the right one it affected exactly 1, set `PasswordHash` to SHA-256 of the new password, moved
`PasswordUpdatedTime` off its old value, left `UserName`/`IsActive` untouched, and made the
superseded password stop working. The rollback then restored the row (hash, time, name, IsActive
all compared back to their originals *before* anything was dropped).

`AppUserRepository.ResetPasswordAsync`'s SQL was smoke-tested against the live DB (2026-07-16), at
the SQL layer only — driving the endpoint needs an **Admin** token, and see the deadlock above. Run
inside `BEGIN TRAN … ROLLBACK`; 17/17. The SELECT found `SysConfig.appConfig` and `DefaultPasswordHashFrom`'s
rule reproduced in SQL yielded 64-char lowercase hex; the UPDATE affected **0 rows for an unknown
user** (the 404 path) and exactly **1** for the target (the 204 path), set `PasswordHash` to
SHA-256 of the SysConfig `defaultPassword`, moved `PasswordUpdatedTime` off its old value to within
60 s of now, and left `UserName`, `IsActive` and the `AppUserRole` rows untouched. The rollback
restored every column, and the live hash was confirmed *not* to be the default afterwards — the one
real credential still unknown to everyone, as it must be. One check is a **guard, not a result**:
`defaultPassword` is asserted ASCII, because `PasswordHasher.Sha256Hex` hashes UTF-8 while
`HASHBYTES` over `nvarchar` hashes UTF-16LE — the comparison is only valid where those coincide, and
the guard fails loudly if a future default leaves ASCII rather than silently comparing the wrong
encoding.

Two honest caveats. The statements were **transcribed** from `AuthRepository` / `AppUserRepository`,
not executed through them — so this proves the SQL, not that the repository sends exactly this SQL
(that link is C#, and only a reader catches it). And the **claim→SQL path over HTTP is still
uncovered live** — for the profile endpoints, change-password, and reset-password alike: only
`AuthorizationTests` exercises it, with a mocked repo. Closing that needs the password dance, which
temporarily overwrites the real credential outside a transaction — ask before doing it. It was
weighed and declined once (2026-07-16): `AuthorizationTests` already covers 401/403/204 and the
claim path through the **real** middleware and JWT validation, so the increment is live proof of the
SysConfig signing key end-to-end — judged not worth leaving the only credential overwritten outside
a transaction for.

The bearer pipeline was smoke-tested the same day, but only as far as a password-free check reaches:
every controller (`approles`, `appusers`, `partners`, `courses`, `course-groups`, `publishstatuses`,
`featured-promo-items`, `lookups/*`) → 401 with no token and with a garbage token, and login still
anonymous — it answered its own `Invalid credentials.` body, which is how you tell the endpoint ran
rather than the middleware short-circuiting. **Not** checked live: a real token from a real login
opening a protected endpoint, since that needs the password dance above. `AuthorizationTests` covers
that path with a mocked key, and both sides read the key through one method — but if you want the
live proof, that's the gap to close.

## Three kinds of 409 — two testable, one not

- **Duplicate-key 409 on `POST`** — the controller checks `ExistsAsync` itself and returns
  `Conflict`. Fully unit-testable, and tested: `AppRolesControllerTests.Create_returns_409_when_roleid_exists`,
  `AppUsersControllerTests.Create_returns_409_when_userid_exists`,
  `PublishStatusesControllerTests.Create_returns_409_when_pkid_exists`. Applies only to the
  user-supplied-PK entities (AppRole, AppUser, PublishStatus).
- **UNIQUE natural-key 409 on `POST`/`PUT`** — `FeaturedPromoItem`'s (ScheduleOn,
  TrainingCenter_pkid, Slot) is UNIQUE. The controller checks it via `SlotTakenAsync` *before*
  insert, so unlike the FK-547 409 it **is** unit-testable. An update excludes its own pkid, so
  re-saving an unchanged row is not a self-conflict.
- **FK-547 409 on `DELETE`** — the controller catches `SqlException ex when (ex.Number == 547)`.
  **Not** unit-testable: `SqlException` has no public constructor, so a mocked repo can't throw a
  realistic one. Partner / CourseGroup / Course all omit it for that reason — don't mistake the
  absence for an oversight; it needs a live-DB test.
- Repository SQL has **no** automated coverage at all — smoke-test it (see `docs/adding-a-feature.md`).

## Reordering under a UNIQUE constraint needs a parking value

`FeaturedPromoItem` slots are 1..3 and unique per (date, centre), so `move-up` / `move-down`
cannot simply swap the two rows — the UPDATE would trip the unique index mid-statement. Instead
the transaction parks the occupant on **slot 0**, moves the mover, then lands the occupant.
Reuse this shape for any future reorder under a unique key.
