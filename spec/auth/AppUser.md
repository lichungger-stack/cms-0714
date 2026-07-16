# Build Spec for AppUser
- database schema: `.\database\auth.sql`

---

## Summary

`AppUser` is a **login account** table. Its true primary key is the **string** `UserId`
(the IDENTITY `pkid` is display-only, shown as 主代碼) — so it follows the **string-PK, N-N**
pattern of the reference feature **AppRole**. It has an N-N relationship with `AppRole`
through the `AppUserRole` junction (the same junction AppRole uses, keyed here on `UserId`).

`PasswordHash` is a **backend-only** column: it is never sent to or received from the
frontend, never appears in `AppUserRequest` or any Angular model, and is set by the server
(see the Password section). This is the one place this feature departs from the AppRole template.

| Item | Detail |
|------|--------|
| Primary Key | **string** `UserId` nvarchar(200) (IDENTITY `pkid` is display-only) |
| Foreign Keys | None on AppUser itself |
| Required Fields | `UserId`, `UserName`, `IsActive`, `PasswordHash` (server-set) |
| N-N Relationships | `AppUserRole` (`UserId` ↔ `RoleId`) → AppRole multiselect + `RoleCount` |
| Primary-Foreign Links | `AppUserRole` (junction only — surfaced as the role multiselect, not a list button) |
| Query Filters | keyword (`UserId`, `UserName`); `IsActive` tri-state bool |
| Default Sort | `UserId ASC` (mirrors AppRole) |

---

## Localization

### Chinese Table Name

- AppUser: 使用者
- Description: 系統登入帳號，含啟用狀態與密碼雜湊；透過 AppUserRole 指派角色

### Chinese Column Names

- pkid: 主代碼
- UserId: 使用者代碼
- UserName: 使用者名稱
- IsActive: 啟用
- PasswordHash: 密碼雜湊 (後端專用，不顯示於前端)
- PasswordUpdatedTime: 密碼更新時間

---

## Required Fields

Required (NOT NULL):
- `UserId` (nvarchar(200)) — the string PK; editable on **Add**, read-only on **Edit**.
- `UserName` (nvarchar(200)).
- `IsActive` (bit, default 1) — always sent (unchecked = `false`).
- `PasswordHash` (nvarchar(800)) — **server-set only**, not part of the request/response DTOs.

Optional (nullable):
- `PasswordUpdatedTime` (datetime) — server-set; surfaced read-only in the detail view.

---

## Foreign Keys

`AppUser` has no outgoing FK columns.

**N/A**

---

## Foreign-Primary Links

`AppUser` has no outgoing FK columns.

**N/A**

---

## Primary-Foreign Links

`AppUserRole` references `AppUser.UserId`. This is an **N-N junction**, not a child-list
target — it is surfaced as the **role multiselect** on the form and the **角色** chips on the
detail page (mirroring how AppRole surfaces its user multiselect), **not** as a
Primary-Foreign list button.

No other table references `AppUser`, so there are **no** Primary-Foreign link buttons.

---

## N-N Relationships

- **Junction**: `AppUserRole` — FK columns `UserId` (→ AppUser) and `RoleId` (→ AppRole).
- **Related entity (B)**: `AppRole`; lookup endpoint **`GET /api/lookups/app-roles`** (new).
- **List / Detail**: show `RoleCount` in the list (subquery over `AppUserRole`); show role
  labels as chips in the detail (`RoleName (RoleId)`), resolved via the app-roles lookup.
- **Form**: `p-multiselect`, `optionValue="roleId"`, `optionLabel="label"`, `[maxSelectedLabels]="9999"`.
- **Request field**: `RoleIds: List<string>`.
- **Sync pattern** (delete-then-reinsert, keyed on `UserId`):
  1. `DELETE FROM AppUserRole WHERE UserId = @UserId;`
  2. `INSERT INTO AppUserRole (UserId, RoleId) VALUES (@UserId, @RoleId);` for each RoleId.

  Runs inside the create/update transaction. On **create**, sync happens after the INSERT
  (the junction keys on the string `UserId`, which is supplied — no `SCOPE_IDENTITY()` needed,
  exactly like AppRole). On **delete**, remove the `AppUserRole` rows first (the FK is not
  `ON DELETE CASCADE`), then the `AppUser` row.

---

## Query Filters

`POST /api/appusers/query` accepts:

- **keyword**: string — `LIKE` on `UserId` and `UserName`. (`PasswordHash` is never searched.)
- **IsActive**: bool? — tri-state (null = no filter; true/false = exact match on `IsActive`).

No FK filters, no date-range filters.

---

## Password (backend-only column) — the one departure from AppRole

`PasswordHash` and its rules exist **only** on the server:

- **Excluded** from `AppUser` (response), `AppUserRequest`, and every Angular model. No API
  input, no API output, no form field.
- **On CREATE**: read `SysConfig.configValue` where `configKey = 'appConfig'`, parse the
  JSON, extract the `defaultPassword` property, hash it with **SHA-256** (UTF-8 bytes,
  lowercase hex — matches the 64-char format of existing rows), and store it as
  `PasswordHash`. Also stamp `PasswordUpdatedTime = GETDATE()`.
- **On UPDATE**: `PasswordHash` and `PasswordUpdatedTime` are **left untouched** — the
  `UPDATE` statement does not mention either column.
- **Reset endpoint** (the "separate reset-password endpoint" carve-out): `POST
  /api/appusers/{id}/reset-password` re-derives the default-password hash from `SysConfig`
  and writes `PasswordHash` + `PasswordUpdatedTime`. This is the only non-create path that
  changes the hash.

Helper: `Sha256Hex(string)` (private static in the repository) using
`System.Security.Cryptography.SHA256`. Config read: `SELECT configValue FROM SysConfig
WHERE configKey = 'appConfig'`, parsed with `System.Text.Json.JsonDocument`
(`.RootElement.GetProperty("defaultPassword").GetString()`).

---

## Lookup Endpoints Required

| Route | Status | Returns |
|-------|--------|---------|
| `GET /api/lookups/app-roles` | **New** | `AppRole` options — `{ roleId, roleName, label }` where `label = "RoleName (RoleId)"`, ordered by `RoleName ASC`. |
| `GET /api/lookups/app-users` | Exists | `{ userId, userName, label }` — already used by AppRole; unchanged. |

---

## API Endpoints

| Method | Route | Notes |
|--------|-------|-------|
| `GET` | `/api/appusers` | List all (`ORDER BY UserId ASC`) |
| `POST` | `/api/appusers/query` | Filtered query (body: `AppUserQuery`) |
| `GET` | `/api/appusers/{id}` | Get by `UserId` (string) — includes assigned `RoleIds` |
| `POST` | `/api/appusers` | Create — **409** if `UserId` already exists; server sets `PasswordHash` |
| `PUT` | `/api/appusers` | Update — `UserId` from body, immutable; `PasswordHash` untouched |
| `DELETE` | `/api/appusers/{id}` | Delete — removes `AppUserRole` rows first |
| `POST` | `/api/appusers/{id}/reset-password` | Reset `PasswordHash` to the default; `204` (or `404`) |

- `{id}` is a plain `{id}` route param bound to `string` (no `:int`); the client
  `encodeURIComponent`s it.
- **Create 409**: `UserId` is client-supplied, so `POST` checks `ExistsAsync` and returns
  `409 Conflict` (mirrors `AppRolesController`).

---

## Backend Notes

### Models

```csharp
// Models/AppUser.cs — response (NO PasswordHash)
public class AppUser
{
    public int Pkid { get; set; }                 // IDENTITY, display-only
    public string UserId { get; set; } = "";      // string PK
    public string UserName { get; set; } = "";
    public bool IsActive { get; set; }
    public DateTime? PasswordUpdatedTime { get; set; }   // read-only display
    public int RoleCount { get; set; }            // subquery over AppUserRole
    public List<string> RoleIds { get; set; } = [];      // populated on GET by id
    // NOTE: PasswordHash is intentionally absent — never leaves the server.
}

// Models/AppUserRequest.cs — write DTO (NO PasswordHash)
public class AppUserRequest
{
    public string UserId { get; set; } = "";      // immutable in edit mode
    public string UserName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public List<string> RoleIds { get; set; } = [];
}

// Models/AppUserQuery.cs
public class AppUserQuery
{
    public string? Keyword { get; set; }          // LIKE on UserId, UserName
    public bool? IsActive { get; set; }           // tri-state
}

// Models/AppRoleLookup.cs — slim lookup for the role multiselect
public class AppRoleLookup
{
    public string RoleId { get; set; } = "";
    public string RoleName { get; set; } = "";
    public string Label => $"{RoleName} ({RoleId})";
}
```

### SQL — SELECT (shared, `PasswordHash` never selected)

```sql
SELECT u.pkid                AS Pkid,
       u.UserId              AS UserId,
       u.UserName            AS UserName,
       u.IsActive            AS IsActive,
       u.PasswordUpdatedTime AS PasswordUpdatedTime,
       (SELECT COUNT(*) FROM AppUserRole ur WHERE ur.UserId = u.UserId) AS RoleCount
FROM AppUser u
-- GetAll:  ORDER BY u.UserId ASC
-- Query:   WHERE (u.UserId LIKE @kw OR u.UserName LIKE @kw)   -- when keyword present
--          AND u.IsActive = @IsActive                         -- when IsActive present
--          ORDER BY u.UserId ASC
-- GetById: WHERE u.UserId = @UserId   (then a 2nd query loads RoleIds)
```

`GetByIdAsync` second query:
`SELECT RoleId FROM AppUserRole WHERE UserId = @UserId ORDER BY RoleId`.

### SQL — INSERT (server sets the hash; string PK, no SCOPE_IDENTITY needed for the junction)

```sql
INSERT INTO AppUser (UserId, UserName, IsActive, PasswordHash, PasswordUpdatedTime)
VALUES (@UserId, @UserName, @IsActive, @PasswordHash, @PasswordUpdatedTime);
-- @PasswordHash = Sha256Hex(defaultPassword from SysConfig); @PasswordUpdatedTime = DateTime.Now
```

### SQL — UPDATE (PasswordHash / PasswordUpdatedTime deliberately excluded)

```sql
UPDATE AppUser
SET UserName = @UserName,
    IsActive = @IsActive
WHERE UserId = @UserId;
```

### SQL — reset-password

```sql
UPDATE AppUser
SET PasswordHash = @PasswordHash, PasswordUpdatedTime = @PasswordUpdatedTime
WHERE UserId = @UserId;
```

### N-N Sync Pattern

```sql
DELETE FROM AppUserRole WHERE UserId = @UserId;
-- then per RoleId:
INSERT INTO AppUserRole (UserId, RoleId) VALUES (@UserId, @RoleId);
```

### DELETE

```sql
DELETE FROM AppUserRole WHERE UserId = @UserId;   -- FK_AppUserRole_AppUser is not CASCADE
DELETE FROM AppUser     WHERE UserId = @UserId;
```

### Special Column Notes

- **`PasswordHash`**: never in SELECT lists, DTOs, or Angular models; server-set on
  create/reset only. SHA-256 hex of UTF-8 bytes (lowercase).
- **`UserId`** is the string PK; `pkid` is IDENTITY display-only (like `AppRole`).
- **`PasswordUpdatedTime`** is `datetime` → C# `DateTime?`; Dapper returns it with
  `Kind = Unspecified`, so the client appends `'Z'` before formatting (see Frontend).
- No `nchar` columns → no `RTRIM`. No `date`/`time` columns → no new type handler.
- **No RowAudit** — this project has no `RowAuditWriter` (the sample specs' RowAudit is from
  a different codebase; CLAUDE.md flags this). Skip all audit logging.

---

## Frontend Notes

### Model (Angular) — no PasswordHash anywhere

```typescript
// core/models/app-user.model.ts
export interface AppUser {
  pkid: number;
  userId: string;
  userName: string;
  isActive: boolean;
  passwordUpdatedTime: string | null;   // ISO datetime; display with + 'Z'
  roleCount: number;
  roleIds: string[];
}
export interface AppUserRequest {
  userId: string;
  userName: string;
  isActive: boolean;
  roleIds: string[];
}
export interface AppUserQuery {
  keyword?: string | null;
  isActive?: boolean | null;
}
export interface AppRoleLookup {
  roleId: string;
  roleName: string;
  label: string;
}
```

### Routes

| Route | Component |
|-------|-----------|
| `/app-users` | list |
| `/app-users/new` | form (New) |
| `/app-users/:id/edit` | form (Edit) |
| `/app-users/:id` | detail |

`:id` is the string `UserId`; service `encodeURIComponent`s it in `getById`/`delete`/`resetPassword`.

### List component

- `p-table`, sortable + paginated. Columns: 主代碼 (`pkid`), 使用者代碼 (`userId`, links to
  detail), 使用者名稱 (`userName`), 啟用 (`isActive` as `pi-check`/`pi-times` or `p-tag`),
  角色數 (`roleCount`), plus a row-actions column (view / edit / delete).
- Filter drawer (`p-drawer`): keyword input + `IsActive` tri-state (`p-select`: 全部 / 啟用 / 停用).
- Default sort `userId ASC`.
- Session keys: `app-user-list-filters`, `app-user-list-sort`, `app-user-list-page`.

### Detail component

- Read-only fields: 主代碼, 使用者代碼, 使用者名稱, 啟用, 密碼更新時間
  (`{{ (u.passwordUpdatedTime ? (u.passwordUpdatedTime + 'Z') : null) | date:'yyyy-MM-dd HH:mm' }}`,
  fallback 從未 / —).
- 角色 section: role chips (`RoleName (RoleId)`), resolved via the app-roles lookup (mirrors
  AppRole's user chips). "尚未指派角色" when empty.
- Optional **重設密碼** button in the toolbar → calls `resetPassword(userId)`, confirm dialog,
  success toast. (No password is ever shown or entered in the UI.)

### Form component

- Reactive Forms; `forkJoin` loads the app-roles lookup (+ the user on edit).
- Fields: `userId` (text, required, maxlength 200 — **editable on New, disabled on Edit**,
  `getRawValue()` on save), `userName` (text, required, maxlength 200), `isActive`
  (`p-toggleswitch`/checkbox), `roleIds` (`p-multiselect`).
- **No password field of any kind.**
- On New submit, handle **409** (duplicate `UserId`) with a toast.

### Delete Confirmation

```
確定要刪除主代碼 <b>${item.pkid}</b>「${item.userName}」？
```

### Sidebar placement

- Group **系統管理 Admin** — the `使用者 AppUser → /app-users` entry **already exists** in
  `app.ts` / `app.html` (currently a placeholder). No sidebar edit needed; just add the routes.

### Sub-panels (edit mode only)

**N/A**

---

## Files to create / modify

### Backend (CMS.API)

| File | Action |
|------|--------|
| `Models/AppUser.cs` | create (no PasswordHash) |
| `Models/AppUserRequest.cs` | create (no PasswordHash) |
| `Models/AppUserQuery.cs` | create |
| `Models/AppRoleLookup.cs` | create (role multiselect lookup) |
| `Repositories/IAppUserRepository.cs` | create |
| `Repositories/AppUserRepository.cs` | create (SHA-256 helper, SysConfig read, N-N sync, reset) |
| `Controllers/AppUsersController.cs` | create (six endpoints + reset-password) |
| `Repositories/ILookupRepository.cs` + `LookupRepository.cs` | modify — add `GetAppRolesAsync` |
| `Controllers/LookupsController.cs` | modify — add `GET /api/lookups/app-roles` |
| `Program.cs` | modify — register `IAppUserRepository` |

### Frontend (CMS.NG)

| File | Action |
|------|--------|
| `core/models/app-user.model.ts` | create |
| `core/services/app-user.service.ts` | create (getById/delete/resetPassword encode the id) |
| `features/app-users/app-user-list/` (4 files) | create |
| `features/app-users/app-user-detail/` (4 files) | create |
| `features/app-users/app-user-form/` (4 files) | create |
| `app.routes.ts` | modify — add 4 routes (`/new` and `/:id/edit` before `/:id`) |
| `app.ts` / `app.html` | **no change** — sidebar entry already present |

### Tests

| File | Action |
|------|--------|
| `CMS.API.Tests/AppUsersControllerTests.cs` | create — list/filter, get (found + 404), create (201 + 409 dup + 400), update, delete (204 + 404), reset-password |
| `app-user.service.spec.ts` | create — URLs/verbs, `encodeURIComponent` on getById/delete/resetPassword |
| `app-user-list/detail/form.spec.ts` | create — render + required-field enforcement |
