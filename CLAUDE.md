# CMS — Project Guide

Full-stack CMS generated from a SQL Server schema. Backend is a .NET 9 Web API using
Dapper (no EF); frontend is Angular 20 (standalone) with PrimeNG. Code is generated to
match `spec/code-gen.convention.md` and the UI reference screenshots in `spec/ui-sample-*.png`.

## Layout

```
database/           SQL Server schema (source of truth)   admin.sql auth.sql course.sql promotion.sql
spec/               Conventions + feature spec templates + UI screenshots
src/
  global.json       Pins the .NET SDK to 9.0.x
  CMS.sln           Solution (CMS.API + CMS.API.Tests)
  CMS.API/          .NET 9 Web API, Dapper
  CMS.API.Tests/    xUnit + Moq (controller tests, no live DB)
  CMS.NG/           Angular 20 + PrimeNG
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
ng test --watch=false --browsers=ChromeHeadless   # single-run unit tests (see note)
```

Verify a command succeeded by its **exit code** (`$LASTEXITCODE` in PowerShell), not the
localized console text — this machine's .NET output is Traditional Chinese (`建置成功` =
build succeeded, `已通過` = tests passed).

## Environment specifics (this machine)

- `ng` is not on PATH; the CLI is at `C:\Users\Admin\AppData\Roaming\npm\ng.cmd`, and
  `node` lives in `C:\Program Files\nodejs`. Prepend both to `$env:Path` before invoking.
- `ng test` defaults to a **visible** Chrome and will hang headless — always pass
  `--browsers=ChromeHeadless` (or add a `karma.conf.js` defaulting to it).
- Two .NET SDKs are installed (9.0.314, 10.0.300); `src/global.json` pins builds to 9.0.x.

## Backend conventions (CMS.API)

- **Structure**: `Models/`, `Repositories/` (`I{X}Repository` + `{X}Repository`),
  `Controllers/`, `Infrastructure/` (`IDbConnectionFactory` / `SqlConnectionFactory`).
- **Dapper only** — no EF. Repositories open one connection per operation via the factory;
  writes with N-N relations use a transaction.
- **Connection string** `CMS` (in `appsettings.json`):
  `Server=.\SQLEXPRESS;Database=CMS;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False`
- **CORS**: any `localhost` origin (see `Program.cs`).
- **Routes**: `/api/{tablePlural}`; standard six endpoints
  (`GET` all, `POST /query`, `GET /{id}`, `POST`, `PUT` with key in body, `DELETE /{id}`)
  plus `GET /api/lookups/{plural}` for FK/N-N option lists.
- **String PK tables**: route param is `{id}` (no `:int`); the client encodes it with
  `encodeURIComponent`. `PUT` carries the key in the body and treats it as immutable.
- **N-N sync**: delete-then-reinsert the junction rows inside the create/update transaction.
- **`nchar(n)` columns**: `RTRIM()` in every SELECT. `date`→`DateOnly`, `time`→`TimeOnly`
  (register Dapper type handlers in `Program.cs` when first needed).
- **Tests**: controller unit tests with a mocked `I{X}Repository` (Moq) — they run without a
  database, covering list/filter/view/add/edit plus 404/409/400 paths.

## Frontend conventions (CMS.NG)

- **Standalone components**, lazy-loaded via `loadComponent` in `app.routes.ts`.
- **Feature layout**: `features/{table-plural}/{table}-list|-detail|-form/`, each a 4-file
  component (`.ts/.html/.scss/.spec.ts`).
- **API base URL** comes from `src/environments/environment*.ts` (no dev-server proxy):
  `environment.development.ts` → `http://localhost:5000/api`, `environment.ts` → `/api`.
  Swapped by `angular.json` `fileReplacements` under the `development` configuration.
- **Path aliases** (`tsconfig.json`): `@env`, `@env/*`, `@core/*`, `@features/*`.
- **List page**: `p-table` (sortable/paginated) + `p-drawer` filter; persists filters/sort/page
  to `sessionStorage` under `{table}-list-filters | -sort | -page`.
- **Form page**: Reactive Forms; `forkJoin` for parallel lookup calls on init; `p-multiselect`
  for N-N (`optionValue` = the FK key, `[maxSelectedLabels]="9999"`).
- **Sidebar**: add the entry under the right nav group in `app.ts` (`groups` signal) + `app.html`.
- **PrimeNG**: configured in `app.config.ts` via `providePrimeNG({ theme: { preset: Aura } })`,
  `provideAnimationsAsync()`, and `provideHttpClient(withFetch())`. Light mode is forced
  (`darkModeSelector: '.app-dark'`). `primeicons.css` is in `angular.json` styles.
- **Service tests** use `provideHttpClient()` + `provideHttpClientTesting()`; **component tests**
  mock the data service with a jasmine spy and provide `provideRouter([])` + `provideNoopAnimations()`.

## Reference feature — AppRole (系統管理 Admin › 角色 AppRole)

The first implemented feature; use it as the template for new entities. Schema: `database/auth.sql`.

- `AppRole` has a **string PK** `RoleId` (the IDENTITY `pkid` is display-only, shown as 主代碼).
- N-N with `AppUser` via `AppUserRole` → user multiselect + a `使用者數` (UserCount) subquery.
- `RoleId` is editable on Add, **read-only** on Edit (disabled control; `getRawValue()` on save).
- Backend: `AppRolesController` + `LookupsController` (`GET /api/lookups/app-users`,
  label `UserName (UserId)`); `AppRoleRepository` for the queries and junction sync.
- Frontend routes: `/app-roles`, `/app-roles/new`, `/app-roles/:id`, `/app-roles/:id/edit`.

## Adding a new feature

1. Read the table in `database/*.sql` and (optionally) draft a spec from
   `spec/feature-spec.template.md`.
2. Backend: add `{X}`, `{X}Request`, `{X}Query` models; `I{X}Repository` + `{X}Repository`;
   `{X}Controller`; register the repo in `Program.cs`; add any lookup to `LookupsController`.
   Add `{X}ControllerTests` (mocked repo).
3. Frontend: add `core/models/{x}.model.ts`, `core/services/{x}.service.ts`, the three
   `features/{x-plural}/…` components, routes in `app.routes.ts`, and a sidebar entry.
   Add service + component specs.
4. Verify: `dotnet test CMS.sln` and `ng test --watch=false --browsers=ChromeHeadless`.
