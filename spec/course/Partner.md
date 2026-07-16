# Build Spec for Partner
- database schema: `.\database\course.sql`

## Summary

`Partner` represents a training-content partner (合作廠商) — the organisation whose
courses and certifications are offered on the site. It is a small reference/master table
with a short `Name`, an `AppKey` code, two display-name variants (one for the partner menu,
one for the course detail page), a `DisplayOrder`, and an optional logo `ImageFilename`.
It has **no foreign keys**. Several course-domain tables reference `Partner` as a FK target
(`Course`, `Certification`, `PartnerCourseGroup`), so a `GET /api/lookups/partners`
endpoint is also produced.

| Item | Detail |
|------|--------|
| Primary Key | `pkid` smallint IDENTITY |
| Foreign Keys | None |
| Required Fields | `Name`, `AppKey`, `NameOnPartnerMenu`, `NameOnCourseDetailPage`, `DisplayOrder` |
| N-N Relationships | N/A |
| Primary-Foreign Links | `Course`, `Certification`, `PartnerCourseGroup` reference `Partner.pkid` |
| Query Filters | keyword (`Name`, `AppKey`, `NameOnPartnerMenu`, `NameOnCourseDetailPage`) |
| Default Sort | `DisplayOrder ASC`, then `pkid ASC` |

---

## Localization

### Chinese Table Name

- Partner: 合作廠商
- Description: 課程合作廠商主資料

### Chinese Column Names

- pkid: 主代碼
- Name: 廠商名稱
- AppKey: 關鍵字
- NameOnPartnerMenu: 廠商選單顯示名稱
- NameOnCourseDetailPage: 課程明細頁顯示名稱
- DisplayOrder: 顯示順序
- ImageFilename: 圖片檔名

---

## Required Fields

Required (NOT NULL, excluding IDENTITY PK):

- `Name` NOT NULL — `nvarchar(50)`
- `AppKey` NOT NULL — `varchar(10)`
- `NameOnPartnerMenu` NOT NULL — `nvarchar(200)`
- `NameOnCourseDetailPage` NOT NULL — `nvarchar(50)`
- `DisplayOrder` NOT NULL — `int`

Optional (nullable):

- `ImageFilename` — `varchar(50)` NULL

---

## Foreign Keys

`Partner` has no foreign key columns.

**N/A**

---

## Foreign-Primary Links

`Partner` has no foreign key columns.

**N/A**

---

## Primary-Foreign Links

The following tables reference `Partner.pkid` as a FK. Show navigation links in the list and
detail views so the user can jump to the child entity's list filtered by this partner.

- **Course** (`Course.Partner_pkid`)
  - Column header: 對應課程
  - Button label: 查看課程 (icon: `pi pi-book`)
  - Link to `/courses?partnerPkid={pkid}`
  - Course list accepts `partnerPkid` query param → seeds the `Partner_pkid` filter.

- **Certification** (`Certification.Partner_pkid`)
  - Column header: 對應認證
  - Button label: 查看認證 (icon: `pi pi-verified`)
  - Link to `/certifications?partnerPkid={pkid}`

- **PartnerCourseGroup** (`PartnerCourseGroup.Partner_pkid`)
  - Column header: 對應廠商課程群組
  - Button label: 查看課程群組 (icon: `pi pi-sitemap`)
  - Link to `/partner-course-groups?partnerPkid={pkid}`

> Note: these child features may not yet exist. The buttons/routes are documented for when
> they are generated; wire them into the detail view now so they light up as the child
> features come online. (AppRole is currently the only fully-built feature.)

---

## N-N Relationships

`Partner` has no junction tables where it is one of exactly two FK columns.
`PartnerCourseGroup` is **not** a pure junction — it carries its own `pkid`, `DisplayOrder`,
and `Description`, so it is modelled as an independent child entity (see Primary-Foreign
Links), not an N-N of `Partner`.

**N/A**

---

## Query Filters

- **keyword**: string
  - LIKE on `Name`, `AppKey`, `NameOnPartnerMenu`, `NameOnCourseDetailPage`
  - (`ImageFilename` excluded — not an identifying field.)

No FK filters, bool toggles, or date ranges apply to this table.

---

## Lookup Endpoints Required

| Route | Status | Returns |
|-------|--------|---------|
| `GET /api/lookups/partners` | **New** | Slim Partner list `{ pkid, label }`, label = `Name`, ordered by `DisplayOrder ASC`. Consumed by Course/Certification/PartnerCourseGroup FK dropdowns. |

The Partner **form itself needs no lookups** (no FK columns), so `forkJoin` on the form is
not required for this feature.

---

## API Endpoints

| Method | Route | Notes |
|--------|-------|-------|
| `GET` | `/api/partners` | List all (ordered by `DisplayOrder ASC`) |
| `POST` | `/api/partners/query` | Filtered query (body: `PartnerQuery`) |
| `GET` | `/api/partners/{id}` | Get by pkid |
| `POST` | `/api/partners` | Create → returns new pkid |
| `PUT` | `/api/partners` | Update (pkid from body) |
| `DELETE` | `/api/partners/{id}` | Delete |
| `GET` | `/api/lookups/partners` | Slim lookup list (new) |

No special routes, no auth exceptions.

`{id}` is a smallint — the route uses the default int-compatible binding (no string-PK
handling, no `encodeURIComponent` needed).

---

## Backend Notes

### Models

```csharp
public class Partner
{
    public short Pkid { get; set; }
    public string Name { get; set; } = string.Empty;
    public string AppKey { get; set; } = string.Empty;
    public string NameOnPartnerMenu { get; set; } = string.Empty;
    public string NameOnCourseDetailPage { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public string? ImageFilename { get; set; }
}

public class PartnerRequest
{
    public short Pkid { get; set; }               // ignored on create, key on update
    public string Name { get; set; } = string.Empty;
    public string AppKey { get; set; } = string.Empty;
    public string NameOnPartnerMenu { get; set; } = string.Empty;
    public string NameOnCourseDetailPage { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public string? ImageFilename { get; set; }
}

public class PartnerQuery
{
    public string? Keyword { get; set; }
}
```

Data annotations: `[Required]` + `[MaxLength]` on `Name` (50), `AppKey` (10),
`NameOnPartnerMenu` (200), `NameOnCourseDetailPage` (50); `[MaxLength(50)]` on
`ImageFilename` (nullable).

### SQL — SELECT

No JOINs (no FKs). All columns are `nvarchar`/`varchar`/`int` (no `nchar`, so **no RTRIM**).

```sql
SELECT pkid, Name, AppKey, NameOnPartnerMenu, NameOnCourseDetailPage,
       DisplayOrder, ImageFilename
FROM Partner
ORDER BY DisplayOrder ASC, pkid ASC;   -- GetAll

-- Query: same, with a WHERE built from PartnerQuery
WHERE (@Keyword IS NULL
       OR Name LIKE '%' + @Keyword + '%'
       OR AppKey LIKE '%' + @Keyword + '%'
       OR NameOnPartnerMenu LIKE '%' + @Keyword + '%'
       OR NameOnCourseDetailPage LIKE '%' + @Keyword + '%')

-- GetById
WHERE pkid = @Pkid;
```

### SQL — INSERT

Exclude IDENTITY `pkid`.

```sql
INSERT INTO Partner (Name, AppKey, NameOnPartnerMenu, NameOnCourseDetailPage,
                     DisplayOrder, ImageFilename)
VALUES (@Name, @AppKey, @NameOnPartnerMenu, @NameOnCourseDetailPage,
        @DisplayOrder, @ImageFilename);
SELECT CAST(SCOPE_IDENTITY() AS smallint);
```

### SQL — UPDATE

```sql
UPDATE Partner
SET Name = @Name, AppKey = @AppKey, NameOnPartnerMenu = @NameOnPartnerMenu,
    NameOnCourseDetailPage = @NameOnCourseDetailPage, DisplayOrder = @DisplayOrder,
    ImageFilename = @ImageFilename
WHERE pkid = @Pkid;
```

### N-N Sync Pattern

**N/A** — no junction tables.

### Special Column Notes

- `pkid` is `smallint` IDENTITY → C# `short`. `SCOPE_IDENTITY()` cast to `smallint`.
- No `nchar` columns → no `RTRIM()` needed.
- No `date`/`time` columns → no Dapper type handlers needed.
- `ImageFilename` is the only nullable column → `string?`.

### Lookup Repository addition

Add `GetPartnersAsync` to `ILookupRepository` / `LookupRepository`:

```sql
SELECT pkid, Name AS label FROM Partner ORDER BY DisplayOrder ASC;
```

Expose via `LookupsController` → `GET /api/lookups/partners`.

---

## Frontend Notes

### Angular model (`core/models/partner.model.ts`)

```ts
export interface Partner {
  pkid: number;
  name: string;
  appKey: string;
  nameOnPartnerMenu: string;
  nameOnCourseDetailPage: string;
  displayOrder: number;
  imageFilename: string | null;
}

export interface PartnerRequest { /* same fields, pkid optional on create */ }
export interface PartnerQuery { keyword?: string | null; }
```

### Routes (`app.routes.ts`)

| Path | Component |
|------|-----------|
| `/partners` | `partner-list` |
| `/partners/new` | `partner-form` (create) |
| `/partners/:id` | `partner-detail` |
| `/partners/:id/edit` | `partner-form` (edit) |

Register `/new` **before** `/:id`.

### List component

- `p-table`, sortable + paginated. Columns: 主代碼 (pkid), 廠商名稱 (name),
  關鍵字 (appKey), 廠商選單顯示名稱 (nameOnPartnerMenu),
  課程明細頁顯示名稱 (nameOnCourseDetailPage), 顯示順序 (displayOrder),
  圖片檔名 (imageFilename), plus action buttons (view/edit/delete + primary-foreign links).
- Default sort: `displayOrder ASC`.
- Filter drawer (`p-drawer`): a single keyword text input (matches Name / AppKey /
  NameOnPartnerMenu / NameOnCourseDetailPage).
- No FK lookups needed to render the list (no FK columns).

### Detail component

- Read-only field list of all columns.
- Primary-Foreign link buttons in the toolbar / a links row: 查看課程, 查看認證,
  查看課程群組 (see Primary-Foreign Links above).

### Form component

- Reactive Forms. Fields:
  - `name` — text, required, maxlength 50
  - `appKey` — text, required, maxlength 10
  - `nameOnPartnerMenu` — text, required, maxlength 200
  - `nameOnCourseDetailPage` — text, required, maxlength 50
  - `displayOrder` — `p-inputNumber`, required, integer
  - `imageFilename` — text, optional, maxlength 50
- No `forkJoin` (no lookups).
- `pkid` shown read-only (主代碼) in edit mode; hidden/omitted on create (IDENTITY).
- Sticky `p-toolbar` with 儲存 / 取消.

### Delete Confirmation Message

```
確定要刪除主代碼 <b>${item.pkid}</b>「${item.name}」？
```

### Session Storage Keys

| Key | Contents |
|-----|----------|
| `partner-list-filters` | Last query filter values (keyword) |
| `partner-list-sort` | `{ sortField, sortOrder }` |
| `partner-list-page` | `{ first, rows }` |

No incoming cross-entity query params (Partner is a top-level master table).

### Sidebar placement

Nav group **課程管理 Course** (`MENU_GROUP`). Add a 合作廠商 (Partner) entry pointing at
`/partners`. Create the group in `app.ts` (`groups` signal) + `app.html` if it does not
already exist.

### Date Handling

**N/A** — no date/time columns.

### Special Form Behaviors

**N/A** — no auto-defaulting, conditional visibility, or edit-only sub-panels.

---

## Files to Create / Modify

### Backend (`CMS.API`)

| File | Action |
|------|--------|
| `Models/Partner.cs` | create |
| `Models/PartnerRequest.cs` | create |
| `Models/PartnerQuery.cs` | create |
| `Repositories/IPartnerRepository.cs` | create |
| `Repositories/PartnerRepository.cs` | create |
| `Controllers/PartnersController.cs` | create |
| `Repositories/ILookupRepository.cs` | modify — add `GetPartnersAsync` |
| `Repositories/LookupRepository.cs` | modify — add `GetPartnersAsync` |
| `Controllers/LookupsController.cs` | modify — add `GET /api/lookups/partners` |
| `Program.cs` | modify — register `IPartnerRepository` / `PartnerRepository` |

### Frontend (`CMS.NG`)

| File | Action |
|------|--------|
| `core/models/partner.model.ts` | create |
| `core/services/partner.service.ts` | create |
| `features/partners/partner-list/` (4 files) | create |
| `features/partners/partner-detail/` (4 files) | create |
| `features/partners/partner-form/` (4 files) | create |
| `core/services/lookup.service.ts` | modify — add `getPartners()` (if the service exists) |
| `app.routes.ts` | modify — add 4 partner routes |
| `app.ts` / `app.html` | modify — add 課程管理 Course group + 合作廠商 entry |

### Tests

| File | Action |
|------|--------|
| `CMS.API.Tests/PartnersControllerTests.cs` | create — list/filter/get(found+404)/create/update/delete + required-field 400s |
| `core/services/partner.service.spec.ts` | create — URL/verb per method |
| `features/partners/partner-list/partner-list.spec.ts` | create |
| `features/partners/partner-detail/partner-detail.spec.ts` | create |
| `features/partners/partner-form/partner-form.spec.ts` | create — required-field enforcement |
