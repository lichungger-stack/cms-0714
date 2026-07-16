# Adding a new feature

The `/crud` skill automates most of this. Manual steps:

1. Read the table in `database/*.sql` and (optionally) draft a spec from
   `spec/feature-spec.template.md` into `spec/{sub-system}/{Table}.md`.
2. Backend: add `{X}`, `{X}Request`, `{X}Query` models; `I{X}Repository` + `{X}Repository`;
   `{X}Controller`; register the repo in `Program.cs`; add any lookup to `LookupsController`.
   Add `{X}ControllerTests` (mocked repo). See `docs/backend-conventions.md`.
3. Frontend: add `core/models/{x}.model.ts`, `core/services/{x}.service.ts`, the three
   `features/{x-plural}/…` components, routes in `app.routes.ts`, and a sidebar entry.
   Add service + component specs. See `docs/frontend-conventions.md`.
4. Verify: `dotnet test CMS.sln` and `ng test --watch=false --browsers=ChromeHeadless`.
5. **Smoke-test against the live DB** — the unit tests mock `I{X}Repository`, so they prove
   *nothing* about your SQL, JOINs, type handlers, or FK behaviour. `dotnet run` and exercise
   the new routes (Swagger or `curl`), including one filtered `POST /query`. This is how the
   Course `DateOnly` handler was confirmed to work and how a data-quality outlier surfaced.
   (Remember the CJK-argv footgun in `docs/environment.md` when curling a `POST /query` body.)

See `docs/backend-conventions.md` § "Three kinds of 409" for what the mocked tests can and
cannot cover.

## Cross-cutting conventions every feature inherits

Two conventions every feature carries. `/crud` wires both, so this is a checklist for hand-written
code and, mostly, a list of what **not** to quietly un-wire. Full rules and coverage gaps:
`docs/backend-conventions.md` §§ "RowAudit — every write is audited" and "Unexpected errors — one
safe 500", and `docs/frontend-conventions.md` § "Global error handling".

**Row audit — every write leaves a trail.** For a new repository and its pages:

- [ ] Inject `RowAuditWriter`; call `LogInsertAsync` / `LogUpdateAsync` / `LogDeleteAsync` on every
  Insert / Update / Delete. No write path without one — a missing row reads as "nothing happened".
- [ ] Pass the repository's **own `IDbConnection` *and* `IDbTransaction`** (both required — the writer
  opens neither), so the audit rides the same transaction as the change and a failed write leaves no
  orphan row. Guard each call on `rows > 0`.
- [ ] **Update** loads the existing row *before* the UPDATE and logs the changed column names;
  **Delete** loads the row *before* the DELETE so its description survives. Audit the row read back
  inside the transaction, not the request that asked for the change.
- [ ] `ActionDesc`: Insert/Delete = the row's first string column value (or the property marked
  `[RowAuditDescription]`); Update = comma-separated changed column names — names, never values.
  `PrimaryKeyValues` = `pkid` as a string; never INSERT `pkid` (it's IDENTITY). `UserName` = the JWT
  user, fallback `"system"`. `TableName` = the real DB table, not the route slug.
- [ ] Every detail **and** form page puts `<app-row-audit-badge [tableName] [pkid]>` in the toolbar
  `#start` slot; it shows the latest change inline and opens the full trail on click
  (`GET /api/rowaudit?tableName=&pkid=`). The `pkid` to pass is the one `RowAuditWriter` keys on —
  the model's `pkid` property, which on AppRole/AppUser is the numeric IDENTITY, not the route key.

**Errors — one safe 500, one toast.**

- [ ] Let unexpected failures **throw**. `ExceptionHandlingMiddleware` logs the detail server-side
  and returns a generic `500` (`{ "message": "An unexpected error occurred." }`) — no stack trace,
  SQL, or connection string crosses the wire. Never add a per-controller `try/catch` for the
  unexpected, and don't move the middleware out from between `UseCors` and `UseAuthentication`.
- [ ] Leave the meaningful responses — 401 / 403 / 400 / 404 / 409 — alone: they're **returned**, not
  thrown, and pass straight through untouched. Don't route them through the middleware.
- [ ] Frontend: the global interceptor surfaces any `status >= 500` as one friendly toast, so every
  component error handler keeps its `if (err?.status >= 500) return;` guard or it double-toasts. A
  401 still redirects to `/login` — never render it as an inline error.
