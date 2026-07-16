# CMS — Project Guide

Full-stack CMS generated from a SQL Server schema. .NET 9 Web API + Dapper (no EF); Angular 20
(standalone) + PrimeNG. Generated to match `spec/code-gen.convention.md` and `spec/ui-sample-*.png`.

Seven features: AppRole, AppUser, PublishStatus, Partner, CourseGroup, Course, and
FeaturedPromoItem — a board, and the one deliberately **not** the list/detail/form triple. Plus
auth end-to-end: login/JWT, a `/login` page, a Bearer interceptor, a route guard, My Profile
(rename + change password), and one Admin-gated endpoint.

**Auth is security-load-bearing and spans both halves of the stack — never touch it from memory.**
Read `docs/backend-conventions.md` §§ "Login & JWT", "The profile endpoint", "Changing your own
password", "Requiring a token" **and** `docs/frontend-conventions.md` § "Auth" first. Four rules
that look like style and aren't: `[AllowAnonymous]` goes on the `Login` **action**, never the
controller; change-password answers **400, not 401**; reset-password's role failure answers **403,
not 401**; `[Authorize(Roles = …)]` works only via the `RoleClaimType` / `MapInboundClaims = false`
wiring in `Program.cs`. No green test catches any of these.

Those two status codes share one cause worth knowing before you "fix" either: Angular's
`unauthorizedInterceptor` reads *any* 401 outside the login call as an expired session, so it
clears the session and bounces to `/login`. Answering 401 for a mistyped current password or an
under-privileged Admin check would sign that user out instead of showing them the error.

## Reference docs (read on demand — not loaded every session)

| When you're… | Read |
|--------------|------|
| running commands here, or hitting a 400 / build lock / silent pass that smells wrong | `docs/environment.md` |
| touching a repository / controller / model / backend test | `docs/backend-conventions.md` |
| touching an Angular feature / service / component test | `docs/frontend-conventions.md` |
| touching login, JWT, profile/change-password, the reset-password Admin gate, the guard/interceptor, or the Shell/login/profile routes | **both** conventions docs — auth spans them, and the halves share one signing key *and* one password-complexity rule |
| touching the exception middleware, the error interceptors, or any component's error toast | **both** conventions docs — `backend` § "Unexpected errors — one safe 500", `frontend` § "Global error handling"; a 5xx spans them |
| judging whether a rule is actually covered, or adding a test | `docs/testing.md` |
| relating to existing features, scaffolding a lookalike, or reading anything in `spec/` | `docs/features.md` |
| adding a whole new entity end-to-end, or wanting the cross-cutting build checklist (RowAudit + safe-500 every feature inherits) | `docs/adding-a-feature.md` |

That table is the only index of `docs/` — add a doc, add a row. And when trimming this file:
**move the rule into its doc first, then delete it here.** What's left in CLAUDE.md is duplicated on
purpose — each line is a trap you'd hit *before* knowing which doc to open — so a rule that reads as
redundant may be the only copy. The bare-`curl` 401 currently is.

## Layout

```
database/   Schema, source of truth: admin.sql auth.sql course.sql promotion.sql (SSMS-generated;
            RowAudit.ActionDesc is a hand-edit — see the RowAudit trap below)
spec/       Conventions, per-entity build specs, UI screenshots — not all of it is this
            project's truth; check docs/features.md before trusting it
docs/       The table above
.claude/    skills/crud/ = the /crud scaffolder — generates most of a feature, audit calls and badge
            included
src/        global.json pins .NET to 9.0.x · CMS.sln = CMS.API + CMS.API.Tests
  CMS.API/        Models/ Repositories/ Controllers/ Infrastructure/
  CMS.API.Tests/  xUnit + Moq — mocked repos, no live DB anywhere. Shapes: docs/testing.md
  CMS.NG/         Angular 20 + PrimeNG. App is a bare outlet: /login renders chrome-free, every
                  feature is a guarded child of core/layout/shell. features/auth/ is the odd one
                  out: login + profile, no entity, no CRUD service. core/components/ holds the only
                  cross-feature component: RowAuditBadge, in all 12 detail/form toolbars
```

## Commands

Backend (from `src/`):
```bash
dotnet build CMS.sln                    # build API + tests
dotnet test CMS.sln                     # run all backend tests
cd CMS.API && dotnet run                # API at http://localhost:5000, Swagger at /swagger
```

Frontend (from `src/CMS.NG/`):
```bash
npm start                                          # ng serve -> http://localhost:4200
ng build                                           # production build
ng test --watch=false --browsers=ChromeHeadless    # single-run unit tests
```

## Rules that bite before you'd think to open a doc

Full explanations: `docs/environment.md`.

- **Judge success by exit code** (`$LASTEXITCODE`), not console text — .NET output here is
  Traditional Chinese (`建置成功` = build succeeded, `已通過` = tests passed).
- **`ng` and `node` are not on PATH** — prepend `C:\Users\Admin\AppData\Roaming\npm` and
  `C:\Program Files\nodejs`. `ng test` hangs without `--browsers=ChromeHeadless`.
- **`python` is the Windows Store stub** — it fails *silently*, so `python … && next-command` reads
  as a pass. Script with `node`.
- **Three failures that look like app bugs and aren't**: CJK through a Windows argv (**400**), a
  `byte[]` body returned from a PowerShell function (**400**), and a rebuild while `dotnet run`
  holds the DLL lock (MSB3021/MSB3027). A ~560 kB `ng build` bundle warning is expected too.
- **A bare `curl http://localhost:5000/api/approles` answers 401** — that is the app working. Every
  endpoint but `POST /api/Auth/login` needs `Authorization: Bearer <token>`: log in as
  `miles@uuu.com.tw` (the only user; holds Admin) with the SysConfig `defaultPassword`, or use the
  Authorize button in `/swagger`. This login only became possible on 2026-07-16, so **distrust any
  `docs/` line still saying nobody knows a password.** Authority (and the leftover `zz_pwd_backup`
  table): `docs/backend-conventions.md` § "Logging in".
- **RowAudit is wired both ways — do not strip audit calls.** All seven CRUD repositories audit every
  write on the same transaction as the change (`RowAuditWriter`); the read is
  `GET /api/rowaudit?tableName=&pkid=`, behind `RowAuditBadge` in all 12 detail/form toolbars. Four
  traps: `RowAudit.ActionDesc` is a hand-edit to `admin.sql` (`nvarchar`, not the `varchar` SSMS
  writes — reverting silently eats emoji and rare CJK); `AuthRepository` is deliberately **not**
  audited, so self-rename and change-password leave no trace; the log keys on the model's **`pkid`**,
  which on AppRole/AppUser is the display-only IDENTITY, *not* the RoleId/UserId their routes use, so
  asking with the route key returns `[]` and renders as a permanent, plausible "no history yet"; and
  coverage is thin — Delete, the slot move, and every repo's audit calls but Course's, AppUser's and
  FeaturedPromoItem's have never touched a database, and no test executes SQL (the read is the one
  exception). Rules and proof: `docs/backend-conventions.md` § "RowAudit"; build checklist:
  `docs/adding-a-feature.md`.
- **Unexpected errors are one safe 500, one client toast.** `ExceptionHandlingMiddleware` turns any
  *thrown* exception into a generic `500` and logs the detail server-side — stack trace, SQL and
  connection string never cross the wire. The meaningful responses (401 / 403 / 400 / 404 / 409) are
  *returned*, not thrown, so they pass straight through — don't route them here. Two traps: the
  middleware must stay **after `UseCors`, before `UseAuthentication`** in `Program.cs` (reorder and
  the 500 loses its CORS headers, so Angular's `serverErrorInterceptor` never fires — no green test
  catches it); and every component error handler carries `if (err?.status >= 500) return;` so that
  global toast is the *only* 5xx message — skip the guard and it double-toasts. Full rules:
  `docs/backend-conventions.md` § "Unexpected errors — one safe 500",
  `docs/frontend-conventions.md` § "Global error handling"; build checklist: `docs/adding-a-feature.md`.

## Testing reality — in one line

**A green suite proves less than it looks.** Repository SQL has *no* automated coverage, mocked
repos turn credential rules into "returned null", and no controller unit test can see an
`[Authorize]` attribute. Before trusting a pass or writing a test: `docs/testing.md`.
