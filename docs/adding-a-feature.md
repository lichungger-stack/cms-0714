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
