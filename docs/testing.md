# Testing reality — what is actually proven

Read this before trusting a green suite, adding a test, or judging whether a rule is covered.
`CLAUDE.md` routes here; it does not summarise this beyond one line.

There are 244 backend tests (xUnit + Moq) and 390 Angular tests. Both are green, and both are
narrower than they look. The distinction that matters throughout: a test proves a **contract**
(the code returned what the mock was told to return) or it proves a **rule** (the logic itself).
Most of this codebase's tests prove contracts.

## The three shapes of backend test

- **Mocked-repo controller unit tests** (`{Entity}ControllerTests.cs`) — the default. No database.
  They cover list/filter/view/add/edit plus the 404 and 400 paths, login's 401s and JWT
  claims/expiry, and the profile / change-password endpoints' claim-not-body rule. A controller
  unit test calls the action as a **plain method**, so no middleware runs: `[Authorize]` and
  `[Authorize(Roles = "Admin")]` are invisible to it and it would pass just as happily with the
  attribute deleted.
- **`AuthorizationTests`** — the one exception to that shape, and the only class that boots the real
  app (`WebApplicationFactory<Program>`). Authentication and authorization are *middleware*, so this
  is the only place 401-without-a-token, the hostile-body cases, and **reset-password's Admin-only
  403** can be proven at all. It still touches no database — `ConfigureWebHost` swaps in mocked
  repositories, including the `IAuthRepository` that feeds `SigningKeyProvider`.
- **The pure-function suites** — `PasswordPolicyTests`, `PasswordHasherTests`,
  `AppUserDefaultPasswordTests`. The only ones that prove a **rule outright** rather than a
  contract, because nothing (no DB, no middleware) sits between the test and the thing: the
  complexity rule, the SHA-256-lowercase-hex hashing rule, and the
  SysConfig-`defaultPassword`-to-`PasswordHash` rule. `AppUserDefaultPasswordTests` exists because
  `DefaultPasswordHashFrom` was deliberately split out of the SQL and made `internal` (via
  `InternalsVisibleTo` in `CMS.API.csproj`) so the rule could be pinned this way.

## The gap: repository SQL has no automated coverage at all

Every repository's SQL is untested by the suites — by convention, not oversight. Smoke-test it
against the live DB instead (`docs/adding-a-feature.md`), and see
`docs/backend-conventions.md` § "Smoke-test status" for what has been verified and when. Those are
**point-in-time checks, not a regression net**: re-run them when you touch a repository.

That gap bites hardest on login. With the repo mocked, wrong-password / unknown-user /
inactive-user are all just "returned null", so those three tests prove the *contract*, not the
credential rules. **The rules are SQL.** They, FeaturedPromoItem's, the profile rename's,
change-password's and reset-password's have each been smoke-tested once.

Profile, change-password and reset-password are the weakest: all were driven at the **SQL layer
only**, never over HTTP, because reaching those endpoints needs a token and nobody knows a password
(`docs/features.md` § "Live data"). So their claim→SQL path is covered by `AuthorizationTests` with
a mocked repo, and by nothing live.

## Two ways to smoke-test, and which needs permission

- **`BEGIN TRAN … ROLLBACK`** — needs no permission and no backup table. It can set a known password
  *inside* the transaction, exercise the real predicates against it, and still leave no trace. This
  is what change-password's and reset-password's SQL were verified with. Reach for it first.
- **The password dance** (`docs/backend-conventions.md` § "Smoke-testing login without destroying
  the only password") — temporarily overwrites the one real credential **outside** a transaction, so
  **ask first**. It was weighed and declined once (2026-07-16): `AuthorizationTests` already covers
  401/403/204 and the claim path through the real middleware and JWT validation, leaving only live
  proof of the SysConfig signing key end-to-end — not worth leaving the only credential overwritten
  outside a transaction for.

**Minting a known password is a SQL job.** `reset-password` looks like the way to do it, but it is
Admin-gated, so it cannot bootstrap the token it requires.

## Frontend

Service tests use `provideHttpClient()` + `provideHttpClientTesting()`; component tests mock the
data service with a jasmine spy. Details, including the session-storage-leaks-between-specs trap and
the `fake-jwt` helper: `docs/frontend-conventions.md`.

Nothing client-side is a security boundary — the guard and the hidden nav group and the hidden
reset-password button are all cosmetics, so an Angular test proving a button is hidden proves UX,
never access control. The server-side counterpart is what to test for that, and it lives in
`AuthorizationTests`.
