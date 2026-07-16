# CMS — Project Guide

Full-stack CMS generated from a SQL Server schema. Backend is a .NET 9 Web API using Dapper
(no EF); frontend is Angular 20 (standalone) with PrimeNG. Code is generated to match
`spec/code-gen.convention.md` and the UI reference screenshots in `spec/ui-sample-*.png`.

Seven features are built: AppRole, AppUser, PublishStatus, Partner, CourseGroup, Course, and
FeaturedPromoItem — a board, and the one feature that is deliberately **not** the standard
list/detail/form triple.

Plus **auth, end-to-end**: `POST /api/Auth/login` issues a 24 h JWT, every other endpoint
requires one (global fallback policy; `Login` is the lone `[AllowAnonymous]` — an **action**, not
the controller), and Angular has a `/login` page, a Bearer interceptor, and a route guard over
session storage. `PUT /api/Auth/profile` and `POST /api/Auth/change-password`, both behind `/profile`
(**My Profile**), let a user rename and re-password *only themselves* — the UserId comes from the
JWT, never the body. The rules are security-load-bearing (one generic 401, hash compared in SQL,
signing key from SysConfig at runtime, issue and validate sharing that one key, `[AllowAnonymous]`
on the class would silently make both endpoints public, and change-password answers **400, not
401**, for a wrong current password or the 401 interceptor signs the user out over a typo) — read
`docs/backend-conventions.md` § "Login & JWT", § "The profile endpoint", § "Changing your own
password" and § "Requiring a token" plus `docs/frontend-conventions.md` § "Auth" before touching any
of it.

Everything else settles for "any authenticated user"; `POST /api/appusers/{id}/reset-password` is the
API's **one role-gated endpoint** — `[Authorize(Roles = "Admin")]`, answering **403, not 401** (a 401
would have the interceptor sign a non-Admin out for clicking a button). Two things make it fragile:
it works *only* because `Program.cs` sets `RoleClaimType` to the verbatim `role` claim with
`MapInboundClaims = false` — `JwtTokenFactory` writes `role`, not .NET's `ClaimTypes.Role` URI, so
the default inbound mapping would silently 403 everyone, Admin included. And the attribute is the
whole boundary: Angular hides the button on both AppUser pages, but that is cosmetics — a signed-in
non-Admin can POST directly. Only `AuthorizationTests` can prove the gate (see "Testing reality").

## Reference docs (read on demand — not loaded every session)

| When you're… | Read |
|--------------|------|
| running commands here, or hitting a 400 / build lock / silent pass that smells wrong | `docs/environment.md` |
| touching a repository / controller / model / backend test | `docs/backend-conventions.md` |
| touching an Angular feature / service / component test | `docs/frontend-conventions.md` |
| touching login, JWT, the profile/change-password endpoints, the reset-password Admin gate, the guard/interceptor, or the Shell/login/profile routes | **both** conventions docs — auth spans them, and the two halves share one signing key *and* one password-complexity rule |
| relating to existing features, scaffolding a lookalike, or reading anything in `spec/` | `docs/features.md` |
| adding a whole new entity end-to-end | `docs/adding-a-feature.md` |

## Layout

```
database/           SQL Server schema (source of truth)   admin.sql auth.sql course.sql promotion.sql
spec/               Conventions, per-entity build specs, UI screenshots
                    Not all of it is this project's truth — see docs/features.md before trusting it
docs/               Detailed conventions & feature reference (the table above)
src/
  global.json       Pins the .NET SDK to 9.0.x
  CMS.sln           Solution (CMS.API + CMS.API.Tests)
  CMS.API/          .NET 9 Web API, Dapper — Models/ Repositories/ Controllers/ Infrastructure/
  CMS.API.Tests/    xUnit + Moq (controller tests, mocked repo — no live DB)
                    + AuthorizationTests: the one WebApplicationFactory suite (middleware, still no DB)
                      — also the only place the Admin-only reset-password gate is provable
                    + PasswordPolicyTests / PasswordHasherTests / AppUserDefaultPasswordTests:
                      the pure-function suites
  CMS.NG/           Angular 20 + PrimeNG. App is a bare outlet: /login renders chrome-free, and
                    every feature is a guarded child of core/layout/shell
                    features/auth/ is the odd one out: login + profile (rename + change password),
                    no entity, no CRUD service
```

## Commands

Backend (from `src/`):
```bash
dotnet build CMS.sln                    # build API + tests
dotnet test CMS.sln                     # run all backend tests
cd CMS.API && dotnet run                # serve API at http://localhost:5000, Swagger at /swagger
```

Frontend (from `src/CMS.NG/`):
```bash
npm start                               # ng serve -> http://localhost:4200
ng build                                # production build
ng test --watch=false --browsers=ChromeHeadless   # single-run unit tests
```

## Rules that bite before you'd think to open a doc

Full explanations: `docs/environment.md`.

- **Judge success by exit code** (`$LASTEXITCODE`), not console text — .NET output on this machine
  is Traditional Chinese (`建置成功` = build succeeded, `已通過` = tests passed).
- **`ng` and `node` are not on PATH** — prepend `C:\Users\Admin\AppData\Roaming\npm` and
  `C:\Program Files\nodejs`. `ng test` hangs without `--browsers=ChromeHeadless`.
- **`python` is the Windows Store stub** — it fails *silently*, so `python … && next-command`
  reads as a pass. Script with `node`.
- **Three failures that look like app bugs and aren't**: CJK sent through a Windows argv (**400**),
  a `byte[]` body returned from a PowerShell function (**400**), and a rebuild while `dotnet run`
  holds the DLL lock (MSB3021/MSB3027). A ~505 kB bundle warning from `ng build` is expected too.
- **A bare `curl http://localhost:5000/api/approles` now answers 401** — that is the app working.
  Every endpoint but `POST /api/Auth/login` needs `Authorization: Bearer <token>`; hand-test with a
  token from login, or use the Authorize button in `/swagger`.
- **No RowAudit exists** — don't add audit calls.

## Testing reality

Mocked-repo controller unit tests (no DB) cover list/filter/view/add/edit + 404/400, plus login's
401s and JWT claims/expiry, and the profile and change-password endpoints' claim-not-body rule.
`AuthorizationTests` is the one exception to the mocked-controller shape: authentication and
authorization are middleware, so it boots the real app via `WebApplicationFactory` with the
repositories mocked (still no DB) — which is also the only place those endpoints' 401-without-a-token
and hostile-body cases, **and reset-password's Admin-only 403**, can be proven. (A controller unit
test calls the action as a plain method, so `[Authorize(Roles = "Admin")]` never runs and would pass
just as happily with the attribute deleted.) `PasswordPolicyTests` / `PasswordHasherTests` /
`AppUserDefaultPasswordTests` are the *pure-function* suites and so the only ones that prove a rule
outright rather than a contract: the complexity rule, the SHA-256-lowercase-hex hashing rule and the
SysConfig-`defaultPassword`-to-`PasswordHash` rule have no DB or middleware between the test and the
thing.
**Repository SQL has no automated coverage** — smoke-test against the live DB
(`docs/adding-a-feature.md`).

That gap bites hardest on login: with the repo mocked, wrong-password / unknown-user /
inactive-user are all just "returned null", so those three tests prove the *contract*, not the
credential rules. The rules are SQL. They, FeaturedPromoItem's, the profile rename's,
change-password's and reset-password's have each been smoke-tested once — point-in-time only
(`docs/backend-conventions.md`). Profile, change-password and reset-password are the weakest: all
were driven at the **SQL layer only**, never over HTTP, because reaching those endpoints needs a
token and nobody knows a password. So their claim→SQL path is covered by `AuthorizationTests` with a
mocked repo and by nothing live. Closing that needs the password dance in
`docs/backend-conventions.md`, which temporarily overwrites the one real credential outside a
transaction — **ask first** (weighed and declined once, 2026-07-16); a `BEGIN TRAN … ROLLBACK` smoke
test needs no permission and no backup table, and is what change-password's and reset-password's SQL
were verified with (it can set a known password inside the transaction and still leave no trace).
**Minting a known password is a SQL job** — `reset-password` is Admin-gated, so it cannot bootstrap
the token it requires.
