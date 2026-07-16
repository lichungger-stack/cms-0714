# Build Spec for CourseGroup
- database schema: `.\database\course.sql`

---

## Summary

`CourseGroup` is a very small **lookup / reference table** that enumerates the groupings a
course can belong to. It has exactly two columns — an IDENTITY `pkid` and a required
`Description` — and **no foreign keys** and **no N-N relationships**. It is referenced as an
FK target by `Course.CourseGroup_pkid` (nullable, `ON DELETE CASCADE`) and by
`PartnerCourseGroup.CourseGroup_pkid`, so a `GET /api/lookups/course-groups` endpoint is
produced for those FK dropdowns.

| Item | Detail |
|------|--------|
| Primary Key | `pkid` smallint IDENTITY (→ C# `short`) |
| Foreign Keys | None |
| Required Fields | `Description` |
| N-N Relationships | N/A |
| Primary-Foreign Links | `Course` (`Course.CourseGroup_pkid`), `PartnerCourseGroup` (`PartnerCourseGroup.CourseGroup_pkid`) — features not yet built, see note |
| Query Filters | keyword (`Description`) |
| Default Sort | `pkid ASC` |

> Shape-wise this is the simplest entity in the system so far — even simpler than `Partner`
> (which had six columns). Follow the `Partner` build as the closest template: IDENTITY
> smallint PK, no FKs, no N-N, a single keyword filter, and a new lookup endpoint.

---

## Localization

### Chinese Table Name

- CourseGroup: 課程群組
- Description: 課程分群主資料（課程所屬的群組）

### Chinese Column Names

- pkid: 主代碼
- Description: 群組說明

---

## Required Fields

Required (NOT NULL, excluding IDENTITY PK):

- `Description` NOT NULL — `nvarchar(100)`

Optional (nullable): none.

---

## Foreign Keys

`CourseGroup` has no foreign key columns.

**N/A**

---

## Foreign-Primary Links

`CourseGroup` has no foreign key columns.

**N/A**

---

## Primary-Foreign Links

The following tables reference `CourseGroup.pkid` as an FK target:

- **Course** (`Course.CourseGroup_pkid` → `CourseGroup.pkid`, nullable, `ON DELETE CASCADE`)
  - Column header: 對應課程
  - Button label: 查看課程 (icon: `pi pi-book`)
  - Link target: `/courses?courseGroupPkid={pkid}`
- **PartnerCourseGroup** (`PartnerCourseGroup.CourseGroup_pkid` → `CourseGroup.pkid`)
  - Column header: 對應廠商課程群組
  - Button label: 查看廠商課程群組 (icon: `pi pi-sitemap`)
  - Link target: `/partner-course-groups?courseGroupPkid={pkid}`

> **Deferred.** Neither the Course nor the PartnerCourseGroup feature is built yet, so both
> link targets would be dead SPA routes. **Decision:** document them here for completeness
> but **omit the Primary-Foreign link buttons from the build**. When those features land, add
> the buttons to `course-group-detail` and have their list pages honour the
> `courseGroupPkid` query param. (Mirrors the `Partner` / `PublishStatus` deferral note.)

---

## N-N Relationships

`CourseGroup` participates in no pure junction tables. `PartnerCourseGroup` links `Partner`
and `CourseGroup` but is **not** a pure junction — it carries its own `pkid`, `DisplayOrder`,
and `Description`, so it is modelled as an independent child entity (see Primary-Foreign
Links), not an N-N of `CourseGroup`.

**N/A**

---

## Query Filters

`POST /api/course-groups/query` accepts:

- **keyword**: string — LIKE on `Description` (the only string column).

No FK filters, no bool toggles, no date-range filters apply to this table.

---

## Lookup Endpoints Required

| Route | Status | Returns |
|-------|--------|---------|
| `GET /api/lookups/course-groups` | **New** | Slim `CourseGroup` list `{ pkid, label }`, label = `Description`, ordered by `pkid ASC`. Consumed by the Course FK dropdown (and PartnerCourseGroup) when those features are built. |

The `CourseGroup` **form itself needs no lookups** (no FK columns), so `forkJoin` on the form
is not required.

---

## API Endpoints

| Method | Route | Notes |
|--------|-------|-------|
| `GET` | `/api/course-groups` | List all (ORDER BY `pkid ASC`) |
| `POST` | `/api/course-groups/query` | Filtered query (body: `CourseGroupQuery`) |
| `GET` | `/api/course-groups/{id}` | Get by pkid (smallint) |
| `POST` | `/api/course-groups` | Create → returns new pkid |
| `PUT` | `/api/course-groups` | Update (pkid from body) |
| `DELETE` | `/api/course-groups/{id}` | Delete — **409** if still referenced by a Course/PartnerCourseGroup (FK violation) |

- No `[Authorize]` exceptions beyond the app default.
- `{id}` is a smallint — default int-compatible route binding (no string-PK handling, no
  `encodeURIComponent` needed).

---

## Backend Notes

### Models

```csharp
// Models/CourseGroup.cs
public class CourseGroup
{
    public short Pkid { get; set; }
    public string Description { get; set; } = string.Empty;
}

// Models/CourseGroupRequest.cs — pkid ignored on create (IDENTITY), key on update
public class CourseGroupRequest
{
    public short Pkid { get; set; }
    [Required, StringLength(100)]
    public string Description { get; set; } = string.Empty;
}

// Models/CourseGroupQuery.cs
public class CourseGroupQuery
{
    public string? Keyword { get; set; }
}
```

Data annotations: `[Required]` + `[StringLength(100)]` (or `[MaxLength(100)]`) on
`Description`.

### SQL — SELECT

No JOINs (no FKs), no aliases, no `RTRIM` (`Description` is `nvarchar`, not `nchar`).

```sql
SELECT pkid, Description
FROM CourseGroup
ORDER BY pkid ASC;                      -- GetAll

-- Query: same, with a WHERE built from CourseGroupQuery
WHERE (@Keyword IS NULL OR Description LIKE '%' + @Keyword + '%')
ORDER BY pkid ASC;

-- GetById
WHERE pkid = @Pkid;
```

### SQL — INSERT

Exclude IDENTITY `pkid`.

```sql
INSERT INTO CourseGroup (Description)
VALUES (@Description);
SELECT CAST(SCOPE_IDENTITY() AS smallint);
```

### SQL — UPDATE (pkid immutable, in WHERE only)

```sql
UPDATE CourseGroup
SET Description = @Description
WHERE pkid = @Pkid;
```

### SQL — DELETE

```sql
DELETE FROM CourseGroup WHERE pkid = @Pkid;
-- May raise an FK violation if a PartnerCourseGroup references it → controller maps to 409.
-- (Course.CourseGroup_pkid is ON DELETE CASCADE, so those child rows are removed by the DB.)
```

### N-N Sync Pattern

**N/A** — no junction tables.

### RowAudit

If the project's `RowAuditWriter` pattern is in place (as used by AppRole), inject it and log
on INSERT / UPDATE / DELETE (`TableName = "CourseGroup"`, `PrimaryKeyValues = pkid`). If the
sibling `Partner` / `PublishStatus` repositories do **not** yet use `RowAuditWriter`, match
their pattern instead — stay consistent with the existing course-domain repositories.

### Special Column Notes

- `pkid` is `smallint` IDENTITY → C# `short`; `SCOPE_IDENTITY()` cast to `smallint`.
- No `nchar` columns → no `RTRIM()` needed.
- No `date`/`time` columns → no Dapper type handlers needed.
- No nullable columns.

### Lookup Repository addition

Add `GetCourseGroupsAsync` to `ILookupRepository` / `LookupRepository`:

```sql
SELECT pkid, Description AS label FROM CourseGroup ORDER BY pkid ASC;
```

Expose via `LookupsController` → `GET /api/lookups/course-groups`.

---

## Frontend Notes

### Angular model (`core/models/course-group.model.ts`)

```ts
export interface CourseGroup {
  pkid: number;
  description: string;
}

export interface CourseGroupRequest {
  pkid?: number;          // omitted on create, key on update
  description: string;
}

export interface CourseGroupQuery {
  keyword?: string | null;
}
```

### Routes (`app.routes.ts`)

| Path | Component |
|------|-----------|
| `/course-groups` | `course-group-list` |
| `/course-groups/new` | `course-group-form` (create) |
| `/course-groups/:id` | `course-group-detail` |
| `/course-groups/:id/edit` | `course-group-form` (edit) |

Register `/new` **before** `/:id`.

### List component

- `p-table`, sortable + paginated. Columns: 主代碼 (`pkid`), 群組說明 (`description`),
  plus a row actions column (view / edit / delete).
- Default sort: `pkid ASC`.
- Filter drawer (`p-drawer`): a single keyword text input (matches `Description`).
- No FK lookups needed to render the list (no FK columns).
- Persist filters/sort/page to `sessionStorage` (keys below).

### Detail component

- Read-only view of both fields (主代碼, 群組說明). `RowAuditBadgeComponent` in toolbar
  `#start` if that component is used by the sibling features.
- **No** Primary-Foreign link buttons (deferred — see Primary-Foreign Links note).

### Form component

- Reactive Forms. Fields:
  - `description` — text, required, maxlength 100.
- `pkid` shown read-only (主代碼) in edit mode; hidden/omitted on create (IDENTITY).
- No `forkJoin` (no lookups).
- Sticky `p-toolbar` with 儲存 / 取消; `RowAuditBadgeComponent` in `#start` if used by siblings.

### Delete Confirmation Message

```
確定要刪除主代碼 <b>${item.pkid}</b>「${item.description}」？
```

Handle a **409** from delete (row still referenced by a PartnerCourseGroup) with a toast.

### Session Storage Keys

| Key | Contents |
|-----|----------|
| `courseGroup-list-filters` | Last query filter values (keyword) |
| `courseGroup-list-sort` | `{ sortField, sortOrder }` |
| `courseGroup-list-page` | `{ first, rows }` |

No incoming cross-entity query params (CourseGroup is a top-level lookup table).

### Lookup Binding in List

**N/A** — no FK columns; the list renders raw values.

### Date Handling

**N/A** — no date/time columns.

### Special Form Behaviors

**N/A** — no auto-defaulting, conditional visibility, or edit-only sub-panels.

### Sidebar placement

Nav group **課程管理 Course** (`MENU_GROUP`, shared with 合作廠商 Partner). Add a
課程群組 (CourseGroup) entry pointing at `/course-groups`. The group already exists (created
by the Partner feature); if not, create it in `app.ts` (`groups` signal) + `app.html`.

### Sub-panels (edit mode only)

**N/A**

---

## Files to Create / Modify

### Backend (`CMS.API`)

| File | Action |
|------|--------|
| `Models/CourseGroup.cs` | create |
| `Models/CourseGroupRequest.cs` | create |
| `Models/CourseGroupQuery.cs` | create |
| `Repositories/ICourseGroupRepository.cs` | create |
| `Repositories/CourseGroupRepository.cs` | create |
| `Controllers/CourseGroupsController.cs` | create |
| `Repositories/ILookupRepository.cs` | modify — add `GetCourseGroupsAsync` |
| `Repositories/LookupRepository.cs` | modify — add `GetCourseGroupsAsync` |
| `Controllers/LookupsController.cs` | modify — add `GET /api/lookups/course-groups` |
| `Program.cs` | modify — register `ICourseGroupRepository` / `CourseGroupRepository` |

### Frontend (`CMS.NG`)

| File | Action |
|------|--------|
| `core/models/course-group.model.ts` | create |
| `core/services/course-group.service.ts` | create |
| `features/course-groups/course-group-list/` (4 files) | create |
| `features/course-groups/course-group-detail/` (4 files) | create |
| `features/course-groups/course-group-form/` (4 files) | create |
| `core/services/lookup.service.ts` | modify — add `getCourseGroups()` (if the service exists) |
| `app.routes.ts` | modify — add 4 course-group routes (`/new` before `/:id`) |
| `app.ts` / `app.html` | modify — 課程管理 Course group + 課程群組 entry |

### Tests

| File | Action |
|------|--------|
| `CMS.API.Tests/CourseGroupsControllerTests.cs` | create — list/filter, get (found + 404), create, update, delete + required-field 400 |
| `core/services/course-group.service.spec.ts` | create — URL/verb per method |
| `features/course-groups/course-group-list/course-group-list.spec.ts` | create |
| `features/course-groups/course-group-detail/course-group-detail.spec.ts` | create |
| `features/course-groups/course-group-form/course-group-form.spec.ts` | create — required-field enforcement |
