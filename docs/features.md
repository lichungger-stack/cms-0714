# Implemented features & reference templates

Read this when relating a change to existing features, when scaffolding a new entity that
resembles one of the reference features below, or before trusting anything in `spec/`.

## Reading `spec/` — what outranks what

- `spec/{sub-system}/{Entity}.md` — per-entity build specs, written *before* the code
  (`spec/course/Course.md`, `spec/auth/AppUser.md`, …).
- `spec/custom/{Entity}/` — hand-written specs for bespoke UIs (currently only
  `FeaturedPromoItem/`): a `.spec.md` plus annotated `ui-*.spec.png`. These **outrank the generic
  conventions**, and the prose alone under-specifies the layout — read the screenshots.
- `spec/sample1.spec.md`, `spec/sample2.spec.md` — formatting references from a **different
  codebase**. Do **not** treat them as this project's truth: they cite RowAudit, ClassSection and
  print-PDF (`window.print()`), none of which exist here; their copy endpoints and inline-edit
  sub-panels exist only in FeaturedPromoItem, whose Copy is client-side with no endpoint.
  **The one exception is QR**: sample1's "Detail — Inline QR Code" was later built for real on
  Course's detail page (see the Course section below). It is the only sample1-only feature that
  graduated into this codebase — print, its neighbour in that same section, did not.

## Implemented features (7)

| Entity | 中文 | Nav group | API route | Angular route | PK | N-N |
|--------|------|-----------|-----------|---------------|----|-----|
| AppRole | 角色 | 系統管理 Admin | `/api/approles` | `/app-roles` | string `RoleId` (IDENTITY `pkid` display-only) | AppUser |
| AppUser | 使用者 | 系統管理 Admin | `/api/appusers` | `/app-users` | string `UserId` (IDENTITY `pkid` display-only) | AppRole |
| PublishStatus | 發布狀態 | 系統管理 Admin | `/api/publishstatuses` | `/publish-statuses` | user-supplied `tinyint pkid` | — |
| Partner | 合作廠商 | 課程管理 Course | `/api/partners` | `/partners` | `smallint` IDENTITY `pkid` | — |
| CourseGroup | 課程群組 | 課程管理 Course | `/api/course-groups` | `/course-groups` | `smallint` IDENTITY `pkid` | — |
| Course | 課程 | 課程管理 Course | `/api/courses` | `/courses` | `int` IDENTITY `pkid` | Certification, JobCategory |
| FeaturedPromoItem | 上稿作業 | 首頁管理 Home | `/api/featured-promo-items` | `/featured-promo-items` (board — single route) | `int` IDENTITY `pkid` | — |

- **Auth is not in this table** — `AuthController` is the one controller with no entity behind it,
  and neither of its endpoints is a CRUD surface: `POST /api/Auth/login` (JWT, 24 h) and
  `PUT /api/Auth/profile` (the signed-in user renames themselves). Their UI is `/login` (chrome-free,
  outside the shell) and `/profile` (**My Profile** — reached from the header user link, not the
  sidebar), both under `features/auth/`, both served by `AuthService` rather than an entity service.
  Rules: `docs/backend-conventions.md` § "Login & JWT" and `docs/frontend-conventions.md` § "Auth".
- **My Profile has no GET and needs none.** Everything it displays is already on the client —
  UserId/UserName from the stored profile, roles decoded from the token — so it is the one page that
  renders without an API call. It is also not an AppUser editor: the endpoint behind it takes the
  user from the JWT and accepts nothing but a name, so it cannot reach roles, `IsActive` or another
  user's row. Editing *other* users is AppUser's job, and that one is Admin-only by menu.
- Lookups available: `GET /api/lookups/{app-users | app-roles | publish-statuses | partners |
  course-groups | certifications | job-categories | training-centers | promo-codes}` —
  all full slim lists except `promo-codes?term=` (see `docs/backend-conventions.md`).
- Controller unit tests exist for all seven (`{Entity}ControllerTests.cs`, mocked repo).
- **AppRole, AppUser and Course sync N-N junctions.** AppRole and AppUser both key `AppUserRole`
  on their string PK (`RoleId` / `UserId`), so sync runs right after the INSERT. Course keys
  `CourseInCertification` / `CourseJobCategories` on its IDENTITY `pkid`, so its sync runs *after*
  `SCOPE_IDENTITY()` inside the create transaction. Course's junction FKs are `ON DELETE CASCADE`
  (no manual cleanup on delete); AppRole's / AppUser's are not (delete the junction rows first).
- **AppUser.PasswordHash is backend-only** — never in any DTO or Angular model. Set on CREATE by
  SHA-256 hashing the `defaultPassword` from `SysConfig.appConfig` (a JSON blob); left untouched on
  UPDATE; re-set only by `POST /api/appusers/{id}/reset-password` (Admin only). Spec:
  `spec/auth/AppUser.md`.
- Partner/CourseGroup reference the `PartnerCourseGroup` junction *only* as a delete-blocking FK
  (that N-N maintenance feature isn't built yet).
- **Course is the only feature with FK display columns** (see its reference section below).
  Primary-Foreign links *into* CourseFAQ / CourseRelatedLink / HotCourse / CourseRecomm are
  specified in `spec/course/Course.md` but deferred — those routes don't exist yet.

## Reference feature — AppRole / AppUser (string-PK, N-N)

Use these as the template for **string-PK, N-N** entities. Schemas: `database/auth.sql`.
AppUser is the mirror of AppRole; both key the `AppUserRole` junction on their string PK.

- **String PK** (`RoleId` / `UserId`); the IDENTITY `pkid` is display-only, shown as 主代碼.
- N-N via `AppUserRole` → a multiselect + a count subquery (`使用者數 UserCount` on AppRole,
  `角色數 RoleCount` on AppUser). The N-N id list is populated **only on `GET /{id}`** (list/query
  skip it).
- The string PK is editable on Add, **read-only** on Edit (disabled control; `getRawValue()` on save).
- Lookups: `GET /api/lookups/app-users` (label `UserName (UserId)`) and
  `GET /api/lookups/app-roles` (label `RoleName (RoleId)`).
- Frontend routes: `/{plural}`, `/{plural}/new`, `/{plural}/:id`, `/{plural}/:id/edit`.
- AppUser adds one extra: the backend-only `PasswordHash` rules above, and a
  `POST /api/appusers/{id}/reset-password` endpoint surfaced as a 重設密碼 button on **both** the
  detail page and the edit form (add mode has none — a new user's password is already the default).
  It is the API's **one role-gated endpoint**: `[Authorize(Roles = "Admin")]`, 403 for anyone else,
  and the button is hidden from non-Admins on both pages — cosmetically; the attribute is the
  boundary. See `docs/backend-conventions.md` § "Requiring a token" and
  `docs/frontend-conventions.md` § "Auth".

### Live data — and why you cannot just log in

Tiny and easy to misread as broken: **one** AppUser (`miles@uuu.com.tw`, 'Miles Sun', active,
pkid 8), **two** AppRoles (`Admin`, `User`), two `AppUserRole` rows — that user holds both. A
one-row list is correct here, not a filter bug.

The catch for anything auth-related: that user's password is **not** the SysConfig default (as of
2026-07-16, zero users match `SHA256(defaultPassword)`), and only its hash is stored, so **no
one knows a working credential**. You cannot smoke-test `POST /api/Auth/login` without first
making a password you know — see `docs/backend-conventions.md` § "Smoke-testing login without
destroying the only password" for how to do that without destroying the existing one. Make it in
**SQL**: `reset-password` looks like the way to mint a known password, but it is Admin-gated, so
reaching it needs the token you have no password to get.

## Reference feature — Course (FK-dropdown, date, IDENTITY-PK N-N)

Use this as the template for **FK-dropdown, date, and IDENTITY-PK N-N** entities — it is the
largest feature (24 columns) and the only one exercising JOINed labels and `DateOnly`.
Schema: `database/course.sql`. Spec: `spec/course/Course.md` (also records what was
deliberately *not* built, and why).

- **FK labels come from a JOIN**, not from client-side lookup mapping: `CourseRepository`'s
  shared `SelectList` INNER JOINs Partner / PublishStatus and **LEFT** JOINs the nullable
  `CourseGroup_pkid`, returning `PartnerName` / `CourseGroupDescription` /
  `PublishStatusDescription` beside the raw pkids. List + detail render those labels and link to
  `/partners/:id`, `/course-groups/:id`, `/publish-statuses/:id`; the form still loads the
  lookups for its selects. Sort the list on the **label** fields so sorting matches what's shown.
- **Two N-N junctions** (`CourseInCertification`, `CourseJobCategories`) synced delete-then-
  reinsert *after* `SCOPE_IDENTITY()` inside the create transaction. Backed by lookup-only
  endpoints — neither Certification nor JobCategory has a feature (the AppRole↔AppUser pattern).
- **`GET /{id}` alone populates the N-N lists**; list/query skip them deliberately (N+1).
- **Dates**: `DateOnlyTypeHandler` server-side, `core/utils/date.util.ts` client-side.
- **The only feature with a QR code.** The detail page renders a QR of the *public* course page
  (`https://www.uuu.com.tw/Course/Show/{pkid}/{courseId}`) plus a 下載 QR Code button saving
  `{courseId}.png`. It is **client-side only** — no endpoint, no stored image. Helpers:
  `core/utils/qr.util.ts`; conventions: `docs/frontend-conventions.md`.
  Note this **contradicts `spec/course/Course.md`**, which says "No QR code / print-PDF (sample1
  only)" — the spec predates the request that built it. The code is right, that line is stale.
  Print-PDF really was not built, so only the QR half of that line is out of date.
- `forkJoin`s **5** lookups on the form, **3** on the list's filter drawer.
- The list honours incoming `?partnerPkid=` / `?courseGroupPkid=` (overriding saved filter
  state) — ready for the buttons Partner/CourseGroup will grow later.
- `ScheduleOff >= ScheduleOn` is enforced by the controller and the form but **not** by the DB.
  Legacy row `pkid 1980` (`NINS-1`, a 測試 record) violates it and can't be saved until its dates
  are fixed — the only such row out of 1084 at build time.
- Frontend routes: `/courses`, `/courses/new`, `/courses/:id`, `/courses/:id/edit`.

## Reference feature — FeaturedPromoItem (board, UNIQUE natural key, reorder)

**Not a template to copy for standard entities** — it is the one feature that breaks the
list/detail/form triple. Copy it only for another board-shaped UI. Spec:
`spec/custom/FeaturedPromoItem/` (screenshots included — the prose under-specifies the layout).

- **Board UI**: centre tabs → week → 7 days × 3 slots; a single route, no detail/form pages,
  inline editing via a non-routed child component. Full UI rules:
  `docs/frontend-conventions.md`. Copy/Paste is a client-side `sessionStorage` clipboard.
- **UNIQUE natural key** (ScheduleOn, TrainingCenter_pkid, Slot) → a third, *unit-testable*
  source of 409; reorder parks on slot 0 to avoid tripping the index. Both:
  `docs/backend-conventions.md`.
- **Uses two lookups no other feature does**: `training-centers` (centre tabs) and
  `promo-codes?term=` (the only search lookup).

### Live data — what a correct board looks like

Dense and current: **~31.7k rows spanning 2019-05-15 to 2026-08-14**, split evenly across
台北/新竹/台中/高雄 (~7.9k each). The board opens on a fully populated week — all four of those
tabs show every one of the 21 cells (7 days × 3 slots) filled. **線上研討會 (pkid 54) has zero
rows in the entire table**, so that tab is always blank: it is the one tab where an empty board
is expected, not a bug.

### Smoke-test status

FeaturedPromoItem's SQL was smoke-tested once against the live DB (week snap incl. the Sunday
edge, centre filter, duplicate-slot 409, the slot swap, delete). That is a **point-in-time check,
not a regression net** — re-run it when you touch the repository.
