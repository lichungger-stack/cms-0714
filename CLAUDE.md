# CMS — Project Guide

Full-stack CMS generated from a SQL Server schema. Backend is a .NET 9 Web API using Dapper
(no EF); frontend is Angular 20 (standalone) with PrimeNG. Code is generated to match
`spec/code-gen.convention.md` and the UI reference screenshots in `spec/ui-sample-*.png`.

Seven features: AppRole, AppUser, PublishStatus, Partner, CourseGroup, Course, and
FeaturedPromoItem — a board, and the one feature deliberately **not** the standard
list/detail/form triple. Plus **auth, end-to-end**: login/JWT, a `/login` page, a Bearer
interceptor, a route guard, My Profile (rename + change password), and one Admin-gated endpoint.

**Auth is security-load-bearing and spans both halves of the stack — never touch it from memory.**
Read `docs/backend-conventions.md` §§ "Login & JWT", "The profile endpoint", "Changing your own
password", "Requiring a token" **and** `docs/frontend-conventions.md` § "Auth" first. The rules that
look like style points but aren't: `[AllowAnonymous]` belongs on the `Login` **action**, never the
controller; change-password answers **400, not 401**; the reset-password role failure answers
**403, not 401**; and `[Authorize(Roles = …)]` works only because of the `RoleClaimType` /
`MapInboundClaims = false` wiring in `Program.cs`. Each has a footgun behind it that the docs spell
out and a green test suite will not catch.

## Reference docs (read on demand — not loaded every session)

| When you're… | Read |
|--------------|------|
| running commands here, or hitting a 400 / build lock / silent pass that smells wrong | `docs/environment.md` |
| touching a repository / controller / model / backend test | `docs/backend-conventions.md` |
| touching an Angular feature / service / component test | `docs/frontend-conventions.md` |
| touching login, JWT, profile/change-password, the reset-password Admin gate, the guard/interceptor, or the Shell/login/profile routes | **both** conventions docs — auth spans them, and the two halves share one signing key *and* one password-complexity rule |
| judging whether a rule is actually covered, or adding a test | `docs/testing.md` |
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
  CMS.API.Tests/    xUnit + Moq — mocked repos, no live DB anywhere. Shapes: docs/testing.md
  CMS.NG/           Angular 20 + PrimeNG. App is a bare outlet: /login renders chrome-free, and
                    every feature is a guarded child of core/layout/shell
                    features/auth/ is the odd one out: login + profile, no entity, no CRUD service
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
- **A bare `curl http://localhost:5000/api/approles` answers 401** — that is the app working.
  Every endpoint but `POST /api/Auth/login` needs `Authorization: Bearer <token>`; hand-test with a
  token from login, or use the Authorize button in `/swagger`.
- **No RowAudit exists** — don't add audit calls.

## Testing reality — in one line

**A green suite proves less than it looks.** Repository SQL has *no* automated coverage, mocked
repos turn credential rules into "returned null", and no controller unit test can see an
`[Authorize]` attribute. Before trusting a pass or writing a test: `docs/testing.md`.
