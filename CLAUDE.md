# CMS — Project Guide

Full-stack CMS generated from a SQL Server schema. .NET 9 Web API + Dapper (no EF); Angular 20
(standalone) + PrimeNG. Matches `spec/code-gen.convention.md` and `spec/ui-sample-*.png`.

Seven features — AppRole, AppUser, PublishStatus, Partner, CourseGroup, Course, and
FeaturedPromoItem (a board, the one deliberately **not** the list/detail/form triple). Plus auth
end-to-end: login/JWT, a `/login` page, a Bearer interceptor, a route guard, My Profile (rename +
change password), and one Admin-gated endpoint.

**Auth is security-load-bearing, spans both halves of the stack — never touch it from memory.** Read
`docs/backend-conventions.md` §§ "Login & JWT", "The profile endpoint", "Changing your own
password", "Requiring a token" **and** `docs/frontend-conventions.md` § "Auth" first. Four rules
that look like style and aren't, none caught by a green test: `[AllowAnonymous]` goes on the `Login`
**action**, never the controller; change-password answers **400, not 401**; reset-password's role
failure answers **403, not 401**; `[Authorize(Roles = …)]` works only via the `RoleClaimType` /
`MapInboundClaims = false` wiring in `Program.cs`. The two odd status codes are load-bearing: any
non-login 401 makes Angular's `unauthorizedInterceptor` clear the session and bounce to `/login`, so
a 401 for a typo'd password or a failed Admin check signs the user out instead of showing the error.

## Planned work — Course detail "Save as PDF" (design APPROVED, not yet built)

An external-facing one-pager PDF export for the **course detail** page is designed and approved
but **not yet implemented** (2026-07-17, branch `worktree-feature-course-pdf`). Generated
**server-side** with QuestPDF at a new `GET /api/courses/{id}/pdf`; Angular fetches the blob and
downloads it beside the existing QR button. Full design + task list (T1–T5) lives in the gstack
artifact `~/.gstack/projects/lichungger-stack-cms-0714/*-design-*.md`. Traps the plan already
surfaced, if you pick this up:

- **QuestPDF Community is free only under US$1M org revenue** (T5, *blocking* — a business call,
  not engineering) and **throws at render** unless `QuestPDF.Settings.License` is set at startup.
- **CJK:** embed a Noto Sans TC `.ttf` server-side, or Traditional-Chinese glyphs silently drop.
- **Auth:** the endpoint inherits the global `FallbackPolicy` — no per-endpoint `[Authorize]`
  needed. Build the client URL off `environment.apiBaseUrl`, or `authInterceptor` skips the token
  → 401 → `unauthorizedInterceptor` signs the user out.
- **No global error toast exists on this branch** — `course-detail` has no `MessageService` /
  `<p-toast>`, so this feature must add its own (per-component pattern, like `course-list`). Do
  **not** copy the `if (err?.status >= 500) return;` rule below expecting a global toast to catch
  the rest — that "Global error handling" claim is **stale for this worktree** (see `TODOS.md`).
- Labels aren't free from the course GET (cert/job are pkids only) — resolve server-side via
  `LookupRepository`, reusing `CertificationLookup.Label`; mirror the `?? '#'+pkid` fallback.

## Reference docs (read on demand — not loaded every session)

| When you're… | Read |
|--------------|------|
| running commands here, or hitting a 400 / build lock / silent pass that smells wrong | `docs/environment.md` |
| touching a repository / controller / model / backend test | `docs/backend-conventions.md` |
| touching an Angular feature / service / component test | `docs/frontend-conventions.md` |
| touching login, JWT, profile/change-password, the reset-password Admin gate, the guard/interceptor, or the Shell/login/profile routes | **both** conventions docs — auth spans them, sharing one signing key *and* one password-complexity rule |
| touching the exception middleware, the error interceptors, or any component's error toast | **both** — `backend` § "Unexpected errors — one safe 500", `frontend` § "Global error handling" |
| judging whether a rule is actually covered, or adding a test | `docs/testing.md` |
| relating to existing features, scaffolding a lookalike, or reading anything in `spec/` | `docs/features.md` |
| adding a whole new entity end-to-end, or wanting the cross-cutting build checklist (RowAudit + safe-500 every feature inherits) | `docs/adding-a-feature.md` |

That table is the only index of `docs/` — add a doc, add a row. When trimming this file: **move the
rule into its doc first, then delete it here.** What's left is duplicated on purpose — each line is a
trap you'd hit *before* knowing which doc to open. Every trap below is currently mirrored in a doc.

## Worktrees

Work may happen in a **git worktree** under `.claude/worktrees/<name>/` — an isolated checkout on its
own branch, branched from `develop`. The main checkout stays at `C:\dev\cms` (PROJECT_ROOT) on its own
branch; the two don't interfere.

- **Run every command from the worktree dir — never `cd` to PROJECT_ROOT.** Confirm where you are with
  `git rev-parse --show-toplevel` (should end in `.claude\worktrees\<name>`), the branch with
  `git branch --show-current`, and the mapping with `git worktree list`.
- **The branch is ahead of `develop`, not equal to it.** `develop` is an ancestor (`git merge-base
  --is-ancestor develop HEAD`); `git log -1` shows the worktree's own latest commit, so it won't match
  `develop`'s tip once any work lands. Check divergence with `git rev-list --left-right --count
  develop...HEAD`.
- **The git stash stack is shared across all worktrees and the main checkout** — never bare `git stash`
  / `git stash pop` (you could pop another session's work). Prefer a throwaway WIP commit; if you must
  stash, use `git stash push -u -m "<unique-tag>"` and `apply` a captured SHA, never `pop`.

## Layout

```
database/   Schema, source of truth: admin.sql auth.sql course.sql promotion.sql (SSMS-generated;
            RowAudit.ActionDesc is a hand-edit — see the RowAudit trap below)
spec/       Conventions, per-entity build specs, UI screenshots — not all of it is truth; check
            docs/features.md first
docs/       The table above
.claude/    skills/crud/ = the /crud scaffolder — most of a feature, audit calls and badge included
src/        global.json pins .NET to 9.0.x · CMS.sln = CMS.API + CMS.API.Tests
  CMS.API/        Models/ Repositories/ Controllers/ Infrastructure/
  CMS.API.Tests/  xUnit + Moq — mocked repos, no live DB anywhere. Shapes: docs/testing.md
  CMS.NG/         Angular 20 + PrimeNG. Bare outlet: /login renders chrome-free, every feature is a
                  guarded child of core/layout/shell. features/auth/ is the odd one out (login +
                  profile, no entity, no CRUD service). core/components/ = the one cross-feature
                  component, RowAuditBadge, in all 12 detail/form toolbars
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

Full explanations: `docs/environment.md` (toolchain), `docs/backend-conventions.md` (RowAudit, 500).

- **Judge success by exit code** (`$LASTEXITCODE`), not console text — .NET output here is
  Traditional Chinese (`建置成功` = build ok, `已通過` = tests passed).
- **`ng` and `node` are not on PATH** — prepend `C:\Users\Admin\AppData\Roaming\npm` and
  `C:\Program Files\nodejs`. `ng test` hangs without `--browsers=ChromeHeadless`.
- **`python` is the Windows Store stub** — fails *silently*, so `python … && next` reads as a pass.
  Script with `node`.
- **Three failures that look like app bugs and aren't**: CJK through a Windows argv (**400**), a
  `byte[]` body returned from a PowerShell function (**400**), and a rebuild while `dotnet run` holds
  the DLL lock (MSB3021/MSB3027). A ~560 kB `ng build` bundle warning is expected too.
- **A bare `curl http://localhost:5000/api/approles` answers 401** — that is the app working. Every
  endpoint but `POST /api/Auth/login` needs `Authorization: Bearer <token>`: log in as
  `miles@uuu.com.tw` (the only user; holds Admin) with the SysConfig `defaultPassword`, or use
  `/swagger`'s Authorize button. Possible only since 2026-07-16, so **distrust any `docs/` line still
  saying nobody knows a password.** Authority (+ the leftover `zz_pwd_backup` table):
  `docs/backend-conventions.md` § "Logging in".
- **RowAudit is wired both ways — do not strip audit calls.** Seven CRUD repos audit every write on
  the change's own transaction (`RowAuditWriter`); read via `GET /api/rowaudit?tableName=&pkid=`,
  behind `RowAuditBadge` in all 12 detail/form toolbars. Four traps in `docs/backend-conventions.md`
  § "RowAudit": `ActionDesc` is an `nvarchar` hand-edit to `admin.sql` (reverting to SSMS's `varchar`
  silently eats emoji/rare CJK); `AuthRepository` is deliberately **not** audited; the log keys on the
  model's **`pkid`**, which on AppRole/AppUser is the display-only IDENTITY *not* the RoleId/UserId
  their routes use (route key → `[]` → a permanent, plausible fake "no history yet"); coverage is thin
  — no test executes SQL bar the read. Build checklist: `docs/adding-a-feature.md`.
- **Unexpected errors are one safe 500, one client toast.** `ExceptionHandlingMiddleware` turns any
  *thrown* exception into a generic `500`, keeping stack/SQL/connection string server-side. The
  meaningful 401/403/400/404/409 are *returned*, not thrown — don't route them here. Two traps you'll
  hit blind: keep the middleware **after `UseCors`, before `UseAuthentication`** in `Program.cs` (else
  the 500 loses its CORS headers and Angular's `serverErrorInterceptor` never fires — no green test
  catches it); and every component error handler needs `if (err?.status >= 500) return;` (else the
  global toast double-fires). Full: `docs/backend-conventions.md` § "Unexpected errors — one safe
  500", `docs/frontend-conventions.md` § "Global error handling".

## Testing reality — in one line

**A green suite proves less than it looks.** Repository SQL has *no* automated coverage, mocked repos
turn credential rules into "returned null", and no controller unit test can see an `[Authorize]`
attribute. Before trusting a pass or writing a test: `docs/testing.md`.
