# CMS — Full-Stack App

Generated from the database schema in `../database/*.sql` following `../spec/code-gen.convention.md`.

## Projects

| Project | Stack | Port |
|---------|-------|------|
| `CMS.API` | .NET 9 Web API, Dapper (no EF), Swagger | 5000 |
| `CMS.API.Tests` | xUnit + Moq (AppRole controller tests) | — |
| `CMS.NG` | Angular 20 (standalone) + PrimeNG | 4200 |

## Backend — CMS.API

```bash
cd CMS.API
dotnet run
```

- Swagger UI: http://localhost:5000/swagger
- Connection string (`appsettings.json`): `Server=.\SQLEXPRESS;Database=CMS;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False`
- CORS: any `localhost` origin allowed.

### Run backend tests

```bash
dotnet test CMS.sln          # or: cd CMS.API.Tests && dotnet test
```

## Frontend — CMS.NG

```bash
cd CMS.NG
npm install      # already run
npm start        # ng serve on http://localhost:4200
```

- API base URL is taken from `src/environments/environment*.ts` (no dev-server proxy).
  - `environment.development.ts` → `http://localhost:5000/api` (used by `ng serve` / `ng build --configuration development`)
  - `environment.ts` → `/api` (production)
- Path aliases (`tsconfig.json`): `@env`, `@env/*`, `@core/*`, `@features/*`.

### Run frontend tests

```bash
npm test -- --watch=false --browsers=ChromeHeadless
```

## First feature — AppRole (系統管理 Admin › 角色 AppRole)

CRUD over `dbo.AppRole` (string PK `RoleId`, IDENTITY `pkid` for display), with the
N-N `AppUserRole` relationship surfaced as a user multiselect and a `使用者數` count.

| Method | Route |
|--------|-------|
| GET | `/api/approles` |
| POST | `/api/approles/query` |
| GET | `/api/approles/{id}` |
| POST | `/api/approles` |
| PUT | `/api/approles` |
| DELETE | `/api/approles/{id}` |
| GET | `/api/lookups/app-users` |

Frontend routes: `/app-roles` (list), `/app-roles/new` (add), `/app-roles/:id` (view),
`/app-roles/:id/edit` (edit).
