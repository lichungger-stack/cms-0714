# Build Spec for PublishStatus
- database schema: `.\database\admin.sql`

---

## Summary

`PublishStatus` is a small **lookup / reference table** that enumerates the publishing
states an item (a Course or a Promotion) can be in. Each row has a short `Description`
and three boolean flags (`IsDraft`, `IsPublished`, `IsDiscontinued`) that classify the
state. It has **no foreign keys** and **no N-N relationships**. It is referenced as an
FK target by `Course.PublishStatus_pkid` and `Promotion2.PublishStatus_pkid`.

| Item | Detail |
|------|--------|
| Primary Key | `pkid` **tinyint, NOT IDENTITY** — user-supplied byte, editable on Add, read-only on Edit |
| Foreign Keys | None |
| Required Fields | `pkid`, `Description`, `IsDraft`, `IsPublished`, `IsDiscontinued` |
| N-N Relationships | N/A |
| Primary-Foreign Links | `Course` (`PublishStatus_pkid`), `Promotion2` (`PublishStatus_pkid`) — see note (features not yet built) |
| Query Filters | keyword (`Description`), `IsDraft`, `IsPublished`, `IsDiscontinued` (tri-state bools) |
| Default Sort | `pkid ASC` |

> **Non-IDENTITY PK.** Unlike every other entity in this system, `pkid` is **not** an
> IDENTITY column — the client supplies it. Treat it like `AppRole.RoleId`: editable in
> the **New** form, disabled (read-only) in the **Edit** form, immutable on `PUT`.
> The `INSERT` statement therefore **includes** `pkid` and there is **no** `SCOPE_IDENTITY()`.

---

## Localization

### Chinese Table Name

- PublishStatus: 發布狀態
- Description: 項目（課程／促銷）的發布狀態列舉資料

### Chinese Column Names

- pkid: 主代碼
- Description: 狀態說明
- IsDraft: 草稿
- IsPublished: 已發布
- IsDiscontinued: 已停用

---

## Required Fields

Required (NOT NULL):
- `pkid` (tinyint, user-supplied) — required on Add; read-only on Edit
- `Description` (nvarchar(50))
- `IsDraft` (bit)
- `IsPublished` (bit)
- `IsDiscontinued` (bit)

Optional (nullable): none.

> Booleans render as checkboxes/switches; unchecked = `false`, so they are always sent.

---

## Foreign Keys

`PublishStatus` has no foreign key columns.

**N/A**

---

## Foreign-Primary Links

`PublishStatus` has no foreign key columns.

**N/A**

---

## Primary-Foreign Links

The following tables reference `PublishStatus.pkid` as an FK target:

- **Course** (`Course.PublishStatus_pkid` → `PublishStatus.pkid`) — `database/course.sql`
  - Column header: 對應課程
  - Link target: `/courses?publishStatusPkid={pkid}`
- **Promotion2** (`Promotion2.PublishStatus_pkid` → `PublishStatus.pkid`) — `database/promotion.sql`
  - Column header: 對應促銷
  - Link target: `/promotions?publishStatusPkid={pkid}`

> **Deferred.** Neither the Course nor the Promotion feature is implemented yet, so both
> link targets would be dead SPA routes. **Decision:** document them here for completeness
> but **omit the Primary-Foreign link buttons from the build**. When those features land,
> add the buttons to `publish-status-detail` and have their list pages honour the
> `publishStatusPkid` query param.

---

## N-N Relationships

`PublishStatus` participates in no junction tables.

**N/A**

---

## Query Filters

`POST /api/publish-statuses/query` accepts:

- **keyword**: string — LIKE on `Description`.
- **IsDraft**: bool? — tri-state (null = no filter, true/false = exact match on `IsDraft`).
- **IsPublished**: bool? — tri-state exact match on `IsPublished`.
- **IsDiscontinued**: bool? — tri-state exact match on `IsDiscontinued`.

No FK filters, no date-range filters.

---

## Lookup Endpoints Required

| Route | Status | Returns |
|-------|--------|---------|
| `GET /api/lookups/publish-statuses` | **New** | `PublishStatus` options — `{ pkid, description }`, ordered by `pkid ASC`. Added now because Course/Promotion will consume it. |

This feature itself needs no lookup endpoints (no FKs).

---

## API Endpoints

| Method | Route | Notes |
|--------|-------|-------|
| `GET` | `/api/publish-statuses` | List all (ORDER BY `pkid ASC`) |
| `POST` | `/api/publish-statuses/query` | Filtered query (body: `PublishStatusQuery`) |
| `GET` | `/api/publish-statuses/{id}` | Get by pkid (byte) |
| `POST` | `/api/publish-statuses` | Create — body carries user-supplied `pkid`; **409** if pkid already exists |
| `PUT` | `/api/publish-statuses` | Update — pkid from body, immutable |
| `DELETE` | `/api/publish-statuses/{id}` | Delete — **409** if referenced by a Course/Promotion (FK violation) |

- No `[Authorize]` exceptions beyond the app default.
- `{id}` is a plain `{id}` route param bound to `byte` (numeric, user-supplied — not an IDENTITY).
- **Create 409**: because `pkid` is client-supplied, `POST` must check for an existing pkid
  and return `409 Conflict` rather than throwing a PK-violation 500.

---

## Backend Notes

### Models

```csharp
// Models/PublishStatus.cs
public class PublishStatus
{
    public byte Pkid { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsDraft { get; set; }
    public bool IsPublished { get; set; }
    public bool IsDiscontinued { get; set; }
}

// Models/PublishStatusRequest.cs — pkid IS included (non-identity, user-supplied)
public class PublishStatusRequest
{
    public byte Pkid { get; set; }
    [Required, StringLength(50)]
    public string Description { get; set; } = string.Empty;
    public bool IsDraft { get; set; }
    public bool IsPublished { get; set; }
    public bool IsDiscontinued { get; set; }
}

// Models/PublishStatusQuery.cs
public class PublishStatusQuery
{
    public string? Keyword { get; set; }
    public bool? IsDraft { get; set; }
    public bool? IsPublished { get; set; }
    public bool? IsDiscontinued { get; set; }
}
```

### SQL — SELECT

No JOINs, no aliases, no `RTRIM` (Description is `nvarchar`, not `nchar`).

```sql
SELECT pkid AS Pkid, Description, IsDraft, IsPublished, IsDiscontinued
FROM PublishStatus
-- GetAll / Query: ORDER BY pkid ASC
-- Query adds: WHERE (@Keyword IS NULL OR Description LIKE '%'+@Keyword+'%')
--   AND (@IsDraft IS NULL OR IsDraft = @IsDraft)
--   AND (@IsPublished IS NULL OR IsPublished = @IsPublished)
--   AND (@IsDiscontinued IS NULL OR IsDiscontinued = @IsDiscontinued)
-- GetById: WHERE pkid = @Pkid
```

### SQL — Exists check (for Create 409)

```sql
SELECT COUNT(1) FROM PublishStatus WHERE pkid = @Pkid;
```

### SQL — INSERT (pkid included, no SCOPE_IDENTITY)

```sql
INSERT INTO PublishStatus (pkid, Description, IsDraft, IsPublished, IsDiscontinued)
VALUES (@Pkid, @Description, @IsDraft, @IsPublished, @IsDiscontinued);
```

### SQL — UPDATE (pkid immutable, in WHERE only)

```sql
UPDATE PublishStatus
SET Description = @Description, IsDraft = @IsDraft,
    IsPublished = @IsPublished, IsDiscontinued = @IsDiscontinued
WHERE pkid = @Pkid;
```

### SQL — DELETE

```sql
DELETE FROM PublishStatus WHERE pkid = @Pkid;
-- May raise FK violation if a Course/Promotion references it → controller maps to 409.
```

### N-N Sync Pattern

**N/A**

### RowAudit

Inject `RowAuditWriter`; log on INSERT / UPDATE / DELETE (`TableName = "PublishStatus"`,
`PrimaryKeyValues = pkid.ToString()`).
- INSERT: log the new `pkid` + `Description`.
- UPDATE: load existing row, log changed columns via the project's audit helper.
- DELETE: load existing row, log its `Description`.

### Special Column Notes

- **`pkid` is `tinyint`, NOT IDENTITY** → C# `byte`; included in INSERT; immutable on UPDATE.
- No `nchar` columns → no `RTRIM` needed.
- No `date`/`time` columns → no Dapper type handlers needed.

---

## Frontend Notes

### Model (Angular)

```typescript
// core/models/publish-status.model.ts
export interface PublishStatus {
  pkid: number;
  description: string;
  isDraft: boolean;
  isPublished: boolean;
  isDiscontinued: boolean;
}
export interface PublishStatusQuery {
  keyword?: string;
  isDraft?: boolean | null;
  isPublished?: boolean | null;
  isDiscontinued?: boolean | null;
}
```

### Routes

| Route | Component |
|-------|-----------|
| `/publish-statuses` | list |
| `/publish-statuses/new` | form (New) |
| `/publish-statuses/:id` | detail |
| `/publish-statuses/:id/edit` | form (Edit) |

`:id` is numeric but user-supplied; service still `encodeURIComponent`s it in
`getById`/`delete` for consistency with the string-PK convention.

### List component

- `p-table`, sortable + paginated. Columns: 主代碼 (`pkid`), 狀態說明 (`description`),
  草稿 (`isDraft`), 已發布 (`isPublished`), 已停用 (`isDiscontinued`) — booleans as
  `pi-check`/`pi-times` (or `p-tag`), plus a row actions column (view/edit/delete).
- Filter drawer (`p-drawer`): keyword input + three tri-state controls (`p-select` with
  全部 / 是 / 否, or a tri-state checkbox) for `isDraft`, `isPublished`, `isDiscontinued`.
- Default sort `pkid ASC`.

### Form component

- Reactive Forms. Fields: `pkid` (number input — **editable on New, disabled on Edit**,
  use `getRawValue()` on save), `description` (text, required, maxlength 50), and three
  `p-toggleswitch`/checkbox controls for the booleans.
- No `forkJoin` lookups needed (no FKs).
- Sticky `p-toolbar`; `RowAuditBadgeComponent` in toolbar `#start`.
- On New submit, handle **409** (duplicate pkid) with an inline/toast error.

### Detail component

- Read-only view of all five fields. `RowAuditBadgeComponent` in toolbar `#start`.
- **No** Primary-Foreign link buttons (deferred — see Primary-Foreign Links note).

### Session Storage Keys

| Key | Contents |
|-----|----------|
| `publishStatus-list-filters` | Last query filter values |
| `publishStatus-list-sort` | `{ sortField, sortOrder }` |
| `publishStatus-list-page` | `{ first, rows }` |

### Delete Confirmation

```
確定要刪除主代碼 <b>${item.pkid}</b>「${item.description}」？
```

Handle a **409** from delete (row still referenced by a Course/Promotion) with a toast.

### Special Form Behaviors

- `pkid` control: **enabled in New, disabled in Edit** (`getRawValue()` on save) — mirrors
  `AppRole.RoleId`.

### Sidebar placement

- Group: **系統管理 Admin** (existing group, shared with 角色 AppRole).
- Entry: 發布狀態 → `/publish-statuses`.

### Sub-panels (edit mode only)

**N/A**

---

## Files to create / modify

### Backend (CMS.API)

| File | Action |
|------|--------|
| `Models/PublishStatus.cs` | create |
| `Models/PublishStatusRequest.cs` | create |
| `Models/PublishStatusQuery.cs` | create |
| `Repositories/IPublishStatusRepository.cs` | create |
| `Repositories/PublishStatusRepository.cs` | create |
| `Controllers/PublishStatusesController.cs` | create |
| `Controllers/LookupsController.cs` | modify — add `GET /api/lookups/publish-statuses` |
| `Program.cs` | modify — register `IPublishStatusRepository` |

### Frontend (CMS.NG)

| File | Action |
|------|--------|
| `core/models/publish-status.model.ts` | create |
| `core/services/publish-status.service.ts` | create |
| `core/services/lookup.service.ts` | modify — add `getPublishStatuses()` (if lookup service exists) |
| `features/publish-statuses/publish-status-list/` (4 files) | create |
| `features/publish-statuses/publish-status-detail/` (4 files) | create |
| `features/publish-statuses/publish-status-form/` (4 files) | create |
| `app.routes.ts` | modify — add 4 routes (`/new` before `/:id`) |
| `app.ts` + `app.html` | modify — sidebar entry under 系統管理 Admin |

### Tests

| File | Action |
|------|--------|
| `CMS.API.Tests/PublishStatusesControllerTests.cs` | create — list/filter, get (found + 404), create (201 + 409 dup), update, delete (204 + 409) |
| `publish-status.service.spec.ts` | create — asserts URLs/verbs, `encodeURIComponent` on getById/delete |
| `publish-status-list/detail/form.spec.ts` | create — render + required-field enforcement |
