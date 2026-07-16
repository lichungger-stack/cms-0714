# Build Spec for Course
- database schema: `.\database\course.sql`

---

## Summary

`Course` (課程) is the central entity of the course sub-system: the master record for a
training course offered by a partner. It is by far the largest table built so far — 24
columns spanning identity/display metadata, three FK dropdowns, a scheduling window,
pricing, and eight long-form content fields. It is the **first** entity in this codebase to
combine FK nav columns **and** N-N junctions **and** `date` columns, so it touches several
conventions for the first time (see *Firsts* below).

| Item | Detail |
|------|--------|
| Primary Key | `pkid` int IDENTITY (→ C# `int`) — server-assigned, ignored on POST, immutable on PUT |
| Foreign Keys | `Partner_pkid` → `Partner.pkid` (NOT NULL); `CourseGroup_pkid` → `CourseGroup.pkid` (**nullable**, `ON DELETE CASCADE`); `PublishStatus_pkid` → `PublishStatus.pkid` (NOT NULL) |
| Required Fields | `Title`, `CourseId`, `ProdCourseId`, `FriendlyUrl`, `DisplayOrder`, `Partner_pkid`, `PublishStatus_pkid`, `ScheduleOn`, `ScheduleOff`, `Hour`, `ListPrice`, `LearningCredit`, `CanRepeat` |
| N-N Relationships | `CourseInCertification` (Course ↔ Certification); `CourseJobCategories` (Course ↔ JobCategory) |
| Primary-Foreign Links | `CourseFAQ`, `CourseRelatedLink`, `HotCourse` (all → `Course.pkid`); `CourseRecomm` (→ `Course.CourseId`, no DB-level FK) — **all deferred, see below** |
| Query Filters | keyword (`Title`, `OfficialTitle`, `CourseId`, `ProdCourseId`, `FriendlyUrl`); `Partner_pkid`; `CourseGroup_pkid`; `PublishStatus_pkid`; `ScheduleOn` range; `ScheduleOff` range; `CanRepeat` |
| Default Sort | `DisplayOrder ASC, pkid ASC` |

### Firsts — conventions this feature introduces

1. **`date` columns** (`ScheduleOn`, `ScheduleOff`) → first `DateOnly` use. CLAUDE.md:
   *"register Dapper type handlers in `Program.cs` when first needed"* — this is that moment.
2. **FK nav columns in a list** → first JOIN-and-display. AppRole/Partner/CourseGroup/
   PublishStatus have no FK display columns.
3. **N-N with `List<int>` pkids** → AppRole's junction sync is keyed on a *string* (`RoleId`);
   Course's two junctions are keyed on the IDENTITY `pkid`, which does not exist until after
   the INSERT. The sync must therefore run **after** `SCOPE_IDENTITY()` inside the same
   transaction.
4. **`nchar(n)` column** → `Certification.Title` is `nchar(100)`; its lookup needs `RTRIM()`.
   First actual use of that rule.

> **Closest template:** `AppRole` for the N-N junction sync + multiselect; `Partner` for the
> IDENTITY-PK / 409-on-delete shape. Course = both, plus dates and FK dropdowns.

---

## Localization

### Chinese Table Name

- Course: 課程
- Description: 訓練課程主資料 — 課程的完整內容、上下架排程、定價與顯示設定

### Chinese Column Names

Labels for the 14 list columns are taken verbatim from the `/crud` invocation; the remaining
10 columns (form/detail only) are inferred and flagged.

| Column | 中文 | Source |
|--------|------|--------|
| `pkid` | 主代碼 | given |
| `DisplayOrder` | 顯示順序 | given |
| `CourseId` | 簡介代碼 | given |
| `ProdCourseId` | 科目代碼 | given |
| `Title` | 課程名稱 | given |
| `Partner_pkid` | 原廠 | given (FK → `Partner.Name`) |
| `CourseGroup_pkid` | 課程群組 | given (FK → `CourseGroup.Description`) |
| `PublishStatus_pkid` | 上架狀態 | given (FK → `PublishStatus.Description`) |
| `ScheduleOn` | 上架日期 | given |
| `ScheduleOff` | 下架日期 | given |
| `Hour` | 時數 | given |
| `ListPrice` | 定價 | given |
| `LearningCredit` | 點數 | given |
| `CanRepeat` | 允許重聽 | given |
| `OfficialTitle` | 正式課程名稱 | inferred |
| `FriendlyUrl` | 友善網址 | inferred |
| `Material` | 教材 | inferred |
| `Objective` | 課程目標 | inferred |
| `Target` | 適合對象 | inferred |
| `Prerequisites` | 先備知識 | inferred |
| `Outline` | 課程大綱 | inferred |
| `TowardCertOrExam` | 考試／認證說明 | inferred |
| `Note` | 備註 | inferred |
| `OtherInfo` | 其他資訊 | inferred |

> **Note.** The supplied labels deliberately differ from `spec/sample1.spec.md` (which is a
> Course spec from a *different* codebase): `CourseId` is 簡介代碼 (not 課程代碼),
> `LearningCredit` is 點數 (not 學習學分), `Partner` is 原廠 (not 合作廠商), `PublishStatus`
> is 上架狀態 (not 發布狀態). **The `/crud` args win** — sample1 is a formatting reference
> only, and describes features (RowAudit, ClassSection, copy endpoint, QR code, print-PDF,
> inline-edit sub-panels) that do **not** exist in this repo.

---

## Required Fields

Required (NOT NULL, excluding the IDENTITY PK) — 13 fields:

| Column | Type | Notes |
|--------|------|-------|
| `Title` | `nvarchar(200)` | |
| `CourseId` | `varchar(50)` | no UNIQUE constraint in the schema |
| `ProdCourseId` | `varchar(50)` | |
| `FriendlyUrl` | `nvarchar(100)` | |
| `DisplayOrder` | `int` | |
| `Partner_pkid` | `smallint` | FK |
| `PublishStatus_pkid` | `tinyint` | FK |
| `ScheduleOn` | `date` | |
| `ScheduleOff` | `date` | |
| `Hour` | `smallint` | `DEFAULT 0` |
| `ListPrice` | `decimal(9,0)` | `DEFAULT 0` — 0 decimal places |
| `LearningCredit` | `decimal(9,1)` | `DEFAULT 0` — 1 decimal place |
| `CanRepeat` | `bit` | `DEFAULT 0` |

Optional (nullable) — 10 fields: `OfficialTitle` `nvarchar(300)`, `CourseGroup_pkid`
`smallint`, `Material` `nvarchar(500)`, `Objective` `nvarchar(4000)`, `Target`
`nvarchar(500)`, `Prerequisites` `nvarchar(4000)`, `Outline` `nvarchar(max)`,
`TowardCertOrExam` `nvarchar(max)`, `Note` `nvarchar(4000)`, `OtherInfo` `nvarchar(4000)`.

> The four `DEFAULT 0` constraints match the C# defaults for `short` / `decimal` / `bool`, so
> no special handling is needed — but the **form must send an explicit 0**, not null, since the
> columns are NOT NULL.

---

## Foreign Keys

List and Detail resolve each FK to its display label **via a SQL JOIN** (per the `/crud`
instruction: *"resolve it by JOINing to the related table and displaying that column"*).
Form (edit + new) loads the same tables as dropdown options via the lookup endpoints.

- **`Partner_pkid`** → `Partner.pkid` — **NOT NULL**
  - Alias `c.Partner_pkid AS PartnerPkid` in SELECT (the DB name is not a valid C# property).
  - Display / option label = `Partner.Name` → exposed as `PartnerName` on the model.
  - Lookup order: `DisplayOrder ASC, pkid ASC` (matches the existing `GetPartnersAsync`).
  - Dropdown is required — no "無" option.

- **`CourseGroup_pkid`** → `CourseGroup.pkid` — **nullable**, `ON DELETE CASCADE`
  - Alias `c.CourseGroup_pkid AS CourseGroupPkid`.
  - Display / option label = `CourseGroup.Description` → `CourseGroupDescription` (nullable).
  - Lookup order: `pkid ASC` (matches the existing `GetCourseGroupsAsync`).
  - Must use a **LEFT JOIN** and offer a `[showClear]="true"` / "無" option.
  - ⚠️ `ON DELETE CASCADE` means deleting a CourseGroup **silently deletes its Courses**.
    That is the schema's choice, not this feature's; noted so the CourseGroup 409 handler is
    not mistakenly expected to fire for Course rows.

- **`PublishStatus_pkid`** → `PublishStatus.pkid` — **NOT NULL**
  - Alias `c.PublishStatus_pkid AS PublishStatusPkid`.
  - Display / option label = `PublishStatus.Description` → `PublishStatusDescription`.
  - Lookup order: `pkid ASC` (matches the existing `GetPublishStatusesAsync`).

> **Decision — JOIN, not client-side mapping.** `spec/sample1.spec.md` resolves FK labels in
> the browser (`forkJoin` the lookups, map pkid → label). This spec instead JOINs server-side
> and returns `PartnerName` / `CourseGroupDescription` / `PublishStatusDescription` on the
> `Course` model, because the `/crud` args ask for it explicitly. The list still loads the
> three lookups for its **filter-drawer dropdowns**, and the form still needs them for its
> selects — so both mechanisms are present regardless.

---

## Foreign-Primary Links

Outbound navigation from Course → the referenced entity's detail page. **All three targets
are built**, so unlike every prior feature in this repo these links are live, not deferred.

| FK column | Target feature | Link target | Condition |
|-----------|----------------|-------------|-----------|
| `Partner_pkid` | Partner (合作廠商) | `/partners/{partnerPkid}` | always (NOT NULL) |
| `CourseGroup_pkid` | CourseGroup (課程群組) | `/course-groups/{courseGroupPkid}` | **only when not null** |
| `PublishStatus_pkid` | PublishStatus (發布狀態) | `/publish-statuses/{publishStatusPkid}` | always (NOT NULL) |

Rendered as `routerLink` anchors on the FK label in the **list** and **detail** pages. On the
**form** pages the FK is an editable dropdown, so no link is rendered there.

---

## Primary-Foreign Links

Tables that reference `Course` as an FK target:

| Child table | FK column | Cascade | Column header | Button (icon) | Link target |
|-------------|-----------|---------|---------------|---------------|-------------|
| `CourseFAQ` | `Course_pkid` | none | 對應課程問答 | 查看課程問答 (`pi pi-question-circle`) | `/course-faqs?coursePkid={pkid}` |
| `CourseRelatedLink` | `Course_pkid` | none | 對應相關連結 | 查看相關連結 (`pi pi-link`) | `/course-related-links?coursePkid={pkid}` |
| `HotCourse` | `Course_pkid` | none | 對應熱門課程 | 查看熱門課程 (`pi pi-star`) | `/hot-courses?coursePkid={pkid}` |
| `CourseRecomm` | `CourseId` (string) | n/a — **no DB FK** | 對應推薦課程 | 查看推薦課程 (`pi pi-thumbs-up`) | `/course-recomms?courseId={courseId}` |

> **Deferred.** None of these four features exists, so every button would be a dead SPA route.
> **Decision:** document them here, **omit the buttons from this build** — mirrors the
> `CourseGroup` / `Partner` / `PublishStatus` deferral precedent. When those features land, add
> the buttons to `course-detail` and have each child list honour its query param.
>
> `CourseRecomm` is the odd one: it joins on `Course.CourseId` (`varchar(50)`) with **no
> foreign-key constraint declared**, so it neither blocks a delete nor cascades — a deleted
> Course silently orphans its `CourseRecomm` rows. Worth flagging when that feature is built.

---

## N-N Relationships

Two **pure** junction tables (two FK columns, composite PK, no payload columns):

### 1. `CourseInCertification` — Course ↔ Certification

| Column | Type | Notes |
|--------|------|-------|
| `Course_pkid` | `int NOT NULL` | FK → `Course.pkid`, composite PK, `ON UPDATE CASCADE ON DELETE CASCADE` |
| `Certification_pkid` | `int NOT NULL` | FK → `Certification.pkid`, composite PK |

- **Request field**: `CertificationPkids` — `List<int>`
- **Detail view**: read-only chip list of Certification labels.
- **Form (edit + new)**: `p-multiselect`, `optionValue="pkid"`, `[maxSelectedLabels]="9999"`.
- **Lookup**: `GET /api/lookups/certifications` — **new**.
  - Label = `RTRIM(Title)` prefixed with the owning partner: `"{Partner.Name} — {Title}"`
    (`Certification.Title` is `nchar(100)` → **`RTRIM()` required**; it is also **nullable**,
    so coalesce to `''`). A bare `Title` is ambiguous across partners, hence the prefix.
  - Order by `p.DisplayOrder ASC, RTRIM(c.Title) ASC`.
- **Sync**: delete-then-reinsert (below).

### 2. `CourseJobCategories` — Course ↔ JobCategory

| Column | Type | Notes |
|--------|------|-------|
| `Course_pkid` | `int NOT NULL` | FK → `Course.pkid`, composite PK, `ON UPDATE CASCADE ON DELETE CASCADE` |
| `JobCategory_pkid` | `smallint NOT NULL` | FK → `JobCategory.pkid`, composite PK |

- **Request field**: `JobCategoryPkids` — `List<short>`
- **Detail view**: read-only chip list of JobCategory descriptions.
- **Form (edit + new)**: `p-multiselect`, `optionValue="pkid"`, `[maxSelectedLabels]="9999"`.
- **Lookup**: `GET /api/lookups/job-categories` — **new**. Label = `Description`
  (`nvarchar(70)`, no RTRIM). Order by `Description ASC`.
- **Sync**: delete-then-reinsert (below).

> **Decision — build both N-N relations.** Neither `Certification` nor `JobCategory` has a CRUD
> feature, but that is **not** a reason to defer: the AppRole reference feature does exactly
> this today — its `AppUser` multiselect is backed by a lookup-only endpoint with no AppUser
> feature behind it (CLAUDE.md: *"AppUser is currently only a lookup"*). A multiselect needs an
> options endpoint, not a whole feature. This differs from the *Primary-Foreign* links above,
> which are deferred because they'd navigate to routes that genuinely don't exist.
>
> **Cost:** 2 new lookup endpoints + 2 new lookup models. **If you'd rather cut scope**, drop
> both multiselects and the two lookups — the junction rows are then simply left untouched by
> this feature (they cascade-delete with the Course either way). Say so at the confirm step.

---

## Query Filters

`POST /api/courses/query` accepts (body: `CourseQuery`):

- **`Keyword`**: `string?` — LIKE `%kw%` on `Title`, `OfficialTitle`, `CourseId`,
  `ProdCourseId`, `FriendlyUrl`.
  - Deliberately **excludes** the eight long-form columns (`Objective`, `Prerequisites`,
    `Outline`, `TowardCertOrExam`, `Note`, `OtherInfo`, `Material`, `Target`) — per the
    template rule, `nvarchar(max)` / `nvarchar(4000)` scans are slow and rarely useful.
- **`PartnerPkid`**: `short?` — exact match. Dropdown ← `GET /api/lookups/partners`.
- **`CourseGroupPkid`**: `short?` — exact match. Dropdown ← `GET /api/lookups/course-groups`.
- **`PublishStatusPkid`**: `byte?` — exact match. Dropdown ← `GET /api/lookups/publish-statuses`.
- **`ScheduleOnFrom` / `ScheduleOnTo`**: `DateOnly?` — inclusive range on `ScheduleOn`.
- **`ScheduleOffFrom` / `ScheduleOffTo`**: `DateOnly?` — inclusive range on `ScheduleOff`.
- **`CanRepeat`**: `bool?` — tri-state (null = no filter / true / false).

Each filter is independent and AND-ed; a null/blank value contributes no WHERE clause.

---

## Lookup Endpoints Required

| Route | Status | Returns |
|-------|--------|---------|
| `GET /api/lookups/partners` | **Exists** | `{ pkid, name }[]`, order `DisplayOrder ASC, pkid ASC` |
| `GET /api/lookups/course-groups` | **Exists** | `{ pkid, description }[]`, order `pkid ASC` |
| `GET /api/lookups/publish-statuses` | **Exists** | `{ pkid, description }[]`, order `pkid ASC` |
| `GET /api/lookups/certifications` | **New** | `{ pkid, title, partnerName, label }[]`, order `Partner.DisplayOrder, RTRIM(Title)` |
| `GET /api/lookups/job-categories` | **New** | `{ pkid, description }[]`, order `Description ASC` |

The three existing endpoints are reused **as-is** — no changes to `LookupRepository`
signatures. Form `forkJoin` = all 5; list filter drawer `forkJoin` = the first 3.

---

## API Endpoints

| Method | Route | Notes |
|--------|-------|-------|
| `GET` | `/api/courses` | List all, `ORDER BY DisplayOrder ASC, pkid ASC` |
| `POST` | `/api/courses/query` | Filtered query (body: `CourseQuery`) |
| `GET` | `/api/courses/{id}` | Get by pkid — **includes** `CertificationPkids` + `JobCategoryPkids`; 404 if absent |
| `POST` | `/api/courses` | Create — `pkid` ignored (IDENTITY); 201 + `CreatedAtAction`; 400 on missing required field |
| `PUT` | `/api/courses` | Update — `pkid` from body, **immutable**; 404 if absent; 400 on missing required field |
| `DELETE` | `/api/courses/{id}` | Delete — 404 if absent; **409** on FK 547 (CourseFAQ / CourseRelatedLink / HotCourse rows) |

- **Slug decision**: `/api/courses`. CLAUDE.md warns the slug is *"not mechanically derived"*
  and is inconsistent today (`approles`, `partners`, `course-groups`, `publishstatuses`) — but
  `courses` is the unambiguous plural and matches `sample1.spec.md`. Angular route: `/courses`.
- `{id}` is `int` → binds directly, **no** `:int` route constraint, **no** `encodeURIComponent`
  (that is only for the string-PK AppRole).
- **No special endpoints.** `sample1.spec.md`'s `POST /api/courses/{id}/copy` is **out of
  scope** — it belongs to that other codebase and was not requested.
- No `[Authorize]` exceptions (the app has no auth pipeline configured).

---

## Backend Notes

### Models

```csharp
// Models/Course.cs — response model (JOINed FK labels + N-N pkid lists)
public class Course
{
    public int Pkid { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? OfficialTitle { get; set; }
    public string CourseId { get; set; } = string.Empty;
    public string ProdCourseId { get; set; } = string.Empty;
    public string FriendlyUrl { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }

    public short PartnerPkid { get; set; }
    public string PartnerName { get; set; } = string.Empty;          // JOIN Partner.Name
    public short? CourseGroupPkid { get; set; }
    public string? CourseGroupDescription { get; set; }              // LEFT JOIN CourseGroup.Description
    public byte PublishStatusPkid { get; set; }
    public string PublishStatusDescription { get; set; } = string.Empty; // JOIN PublishStatus.Description

    public DateOnly ScheduleOn { get; set; }
    public DateOnly ScheduleOff { get; set; }
    public short Hour { get; set; }
    public decimal ListPrice { get; set; }
    public decimal LearningCredit { get; set; }

    public string? Material { get; set; }
    public string? Objective { get; set; }
    public string? Target { get; set; }
    public string? Prerequisites { get; set; }
    public string? Outline { get; set; }
    public string? TowardCertOrExam { get; set; }
    public string? Note { get; set; }
    public string? OtherInfo { get; set; }
    public bool CanRepeat { get; set; }

    // Populated on GET by pkid only (not on list/query — N+1).
    public List<int> CertificationPkids { get; set; } = [];
    public List<short> JobCategoryPkids { get; set; } = [];
}

// Models/CourseRequest.cs — write DTO (FK pkids only, no nav labels)
public class CourseRequest
{
    public int Pkid { get; set; }                 // ignored on POST, key on PUT

    [Required, StringLength(200)]  public string Title { get; set; } = string.Empty;
    [StringLength(300)]            public string? OfficialTitle { get; set; }
    [Required, StringLength(50)]   public string CourseId { get; set; } = string.Empty;
    [Required, StringLength(50)]   public string ProdCourseId { get; set; } = string.Empty;
    [Required, StringLength(100)]  public string FriendlyUrl { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }

    public short PartnerPkid { get; set; }
    public short? CourseGroupPkid { get; set; }
    public byte PublishStatusPkid { get; set; }

    public DateOnly ScheduleOn { get; set; }
    public DateOnly ScheduleOff { get; set; }
    public short Hour { get; set; }
    public decimal ListPrice { get; set; }
    public decimal LearningCredit { get; set; }

    [StringLength(500)]  public string? Material { get; set; }
    [StringLength(4000)] public string? Objective { get; set; }
    [StringLength(500)]  public string? Target { get; set; }
    [StringLength(4000)] public string? Prerequisites { get; set; }
    public string? Outline { get; set; }            // nvarchar(max) — no length cap
    public string? TowardCertOrExam { get; set; }   // nvarchar(max) — no length cap
    [StringLength(4000)] public string? Note { get; set; }
    [StringLength(4000)] public string? OtherInfo { get; set; }
    public bool CanRepeat { get; set; }

    public List<int> CertificationPkids { get; set; } = [];
    public List<short> JobCategoryPkids { get; set; } = [];
}

// Models/CourseQuery.cs — search DTO
public class CourseQuery
{
    public string? Keyword { get; set; }
    public short? PartnerPkid { get; set; }
    public short? CourseGroupPkid { get; set; }
    public byte? PublishStatusPkid { get; set; }
    public DateOnly? ScheduleOnFrom { get; set; }
    public DateOnly? ScheduleOnTo { get; set; }
    public DateOnly? ScheduleOffFrom { get; set; }
    public DateOnly? ScheduleOffTo { get; set; }
    public bool? CanRepeat { get; set; }
}

// Models/CertificationLookup.cs — new
public class CertificationLookup
{
    public int Pkid { get; set; }
    public string Title { get; set; } = "";
    public string PartnerName { get; set; } = "";
    public string Label => $"{PartnerName} — {Title}";   // mirrors AppUserLookup.Label
}

// Models/JobCategoryLookup.cs — new
public class JobCategoryLookup
{
    public short Pkid { get; set; }
    public string Description { get; set; } = "";
}
```

> `[Required]` etc. are declarative only — the controllers in this repo do **not** rely on
> `ModelState`; they call a private `Validate(request)` returning `BadRequestObjectResult?`
> (see `CourseGroupsController`). Follow that pattern and keep the annotations for Swagger.

### SQL — SELECT

Shared `SelectList` const (mirrors `AppRoleRepository.SelectList`). FK `_pkid` columns **must**
be aliased; `CourseGroup` is a **LEFT** JOIN (nullable FK); `Hour` is bracketed defensively.

```sql
SELECT c.pkid                  AS Pkid,
       c.Title                 AS Title,
       c.OfficialTitle         AS OfficialTitle,
       c.CourseId              AS CourseId,
       c.ProdCourseId          AS ProdCourseId,
       c.FriendlyUrl           AS FriendlyUrl,
       c.DisplayOrder          AS DisplayOrder,
       c.Partner_pkid          AS PartnerPkid,
       p.Name                  AS PartnerName,
       c.CourseGroup_pkid      AS CourseGroupPkid,
       g.Description           AS CourseGroupDescription,
       c.PublishStatus_pkid    AS PublishStatusPkid,
       s.Description           AS PublishStatusDescription,
       c.ScheduleOn            AS ScheduleOn,
       c.ScheduleOff           AS ScheduleOff,
       c.[Hour]                AS [Hour],
       c.ListPrice             AS ListPrice,
       c.LearningCredit        AS LearningCredit,
       c.Material              AS Material,
       c.Objective             AS Objective,
       c.Target                AS Target,
       c.Prerequisites         AS Prerequisites,
       c.Outline               AS Outline,
       c.TowardCertOrExam      AS TowardCertOrExam,
       c.Note                  AS Note,
       c.OtherInfo             AS OtherInfo,
       c.CanRepeat             AS CanRepeat
FROM Course c
     INNER JOIN Partner       p ON p.pkid = c.Partner_pkid
     LEFT  JOIN CourseGroup   g ON g.pkid = c.CourseGroup_pkid
     INNER JOIN PublishStatus s ON s.pkid = c.PublishStatus_pkid
```

- `GetAllAsync` → `{SelectList} ORDER BY c.DisplayOrder ASC, c.pkid ASC`
- `QueryAsync`  → `{SelectList}{whereSql} ORDER BY c.DisplayOrder ASC, c.pkid ASC`
- `GetByIdAsync` → `{SelectList} WHERE c.pkid = @pkid`, **then** two follow-up queries on the
  **same connection** to fill the N-N lists (the AppRole pattern):
  ```sql
  SELECT Certification_pkid FROM CourseInCertification WHERE Course_pkid = @pkid ORDER BY Certification_pkid;
  SELECT JobCategory_pkid   FROM CourseJobCategories   WHERE Course_pkid = @pkid ORDER BY JobCategory_pkid;
  ```
  List/query endpoints do **not** populate the N-N lists (would be N+1).

**No multi-map / `splitOn`** — flat aliased columns are enough, and no existing repository in
this codebase uses multi-map. **No `RTRIM`** on Course itself (no `nchar` columns); `RTRIM` is
needed only in the **Certification lookup**.

`QueryAsync` WHERE fragments (built into a `List<string>` + `DynamicParameters`, Partner/AppRole style):

```sql
(c.Title LIKE @kw OR c.OfficialTitle LIKE @kw OR c.CourseId LIKE @kw
 OR c.ProdCourseId LIKE @kw OR c.FriendlyUrl LIKE @kw)   -- @kw = '%' + keyword.Trim() + '%'
c.Partner_pkid       = @PartnerPkid
c.CourseGroup_pkid   = @CourseGroupPkid
c.PublishStatus_pkid = @PublishStatusPkid
c.ScheduleOn  >= @ScheduleOnFrom      c.ScheduleOn  <= @ScheduleOnTo
c.ScheduleOff >= @ScheduleOffFrom     c.ScheduleOff <= @ScheduleOffTo
c.CanRepeat = @CanRepeat
```

### SQL — INSERT

Excludes the IDENTITY `pkid`. All 23 remaining columns are writable (no computed columns, no
snapshot columns). Runs **inside a transaction** with the two junction syncs.

```sql
INSERT INTO Course (Title, OfficialTitle, CourseId, ProdCourseId, FriendlyUrl, DisplayOrder,
                    Partner_pkid, CourseGroup_pkid, PublishStatus_pkid, ScheduleOn, ScheduleOff,
                    [Hour], ListPrice, LearningCredit, Material, Objective, Target,
                    Prerequisites, Outline, TowardCertOrExam, Note, OtherInfo, CanRepeat)
VALUES (@Title, @OfficialTitle, @CourseId, @ProdCourseId, @FriendlyUrl, @DisplayOrder,
        @PartnerPkid, @CourseGroupPkid, @PublishStatusPkid, @ScheduleOn, @ScheduleOff,
        @Hour, @ListPrice, @LearningCredit, @Material, @Objective, @Target,
        @Prerequisites, @Outline, @TowardCertOrExam, @Note, @OtherInfo, @CanRepeat);
SELECT CAST(SCOPE_IDENTITY() AS int);
```

### SQL — UPDATE

Same 23 columns; `pkid` appears in the `WHERE` only (immutable).

```sql
UPDATE Course
SET Title = @Title, OfficialTitle = @OfficialTitle, CourseId = @CourseId,
    ProdCourseId = @ProdCourseId, FriendlyUrl = @FriendlyUrl, DisplayOrder = @DisplayOrder,
    Partner_pkid = @PartnerPkid, CourseGroup_pkid = @CourseGroupPkid,
    PublishStatus_pkid = @PublishStatusPkid, ScheduleOn = @ScheduleOn, ScheduleOff = @ScheduleOff,
    [Hour] = @Hour, ListPrice = @ListPrice, LearningCredit = @LearningCredit,
    Material = @Material, Objective = @Objective, Target = @Target,
    Prerequisites = @Prerequisites, Outline = @Outline, TowardCertOrExam = @TowardCertOrExam,
    Note = @Note, OtherInfo = @OtherInfo, CanRepeat = @CanRepeat
WHERE pkid = @Pkid;
```

### SQL — DELETE

```sql
DELETE FROM Course WHERE pkid = @pkid;
```

- `CourseInCertification` / `CourseJobCategories` rows are removed by the DB
  (`ON DELETE CASCADE`) — **no manual junction cleanup needed**, unlike `AppRoleRepository`
  whose `AppUserRole` FK has no cascade.
- `CourseFAQ`, `CourseRelatedLink`, `HotCourse` have **no** cascade → SQL error **547** →
  controller maps to **409** (the `CourseGroupsController` / `PartnersController` pattern).

### N-N Sync Pattern

Delete-then-reinsert both junctions inside the create/update transaction. On **create** the
sync must run **after** `SCOPE_IDENTITY()` returns the new pkid:

```sql
DELETE FROM CourseInCertification WHERE Course_pkid = @Pkid;
INSERT INTO CourseInCertification (Course_pkid, Certification_pkid) VALUES (@Pkid, @CertificationPkid);  -- Dapper list-param

DELETE FROM CourseJobCategories   WHERE Course_pkid = @Pkid;
INSERT INTO CourseJobCategories   (Course_pkid, JobCategory_pkid)   VALUES (@Pkid, @JobCategoryPkid);    -- Dapper list-param
```

Both sync helpers `.Distinct()` the incoming list and early-return when empty — same shape as
`AppRoleRepository.SyncUsersAsync`.

### Lookup Repository additions

Add to `ILookupRepository` / `LookupRepository` (existing methods untouched):

```sql
-- GetCertificationsAsync — Title is nchar(100) NULL → RTRIM + coalesce
SELECT c.pkid            AS Pkid,
       RTRIM(ISNULL(c.Title, '')) AS Title,
       p.Name            AS PartnerName
FROM Certification c
     INNER JOIN Partner p ON p.pkid = c.Partner_pkid
ORDER BY p.DisplayOrder ASC, RTRIM(ISNULL(c.Title, '')) ASC;

-- GetJobCategoriesAsync
SELECT pkid AS Pkid, Description FROM JobCategory ORDER BY Description ASC;
```

Expose via `LookupsController` → `GET /api/lookups/certifications`, `GET /api/lookups/job-categories`.

### Special Column Notes

- **`ScheduleOn` / `ScheduleOff` are `date` → `DateOnly`.** First use in this codebase.
  CLAUDE.md: *"`date`→`DateOnly` … register Dapper type handlers in `Program.cs` when first
  needed."* Add `Infrastructure/DateOnlyTypeHandler.cs` (and `TimeOnlyTypeHandler` only when a
  `time` column first appears — Course has none, so **skip it**) and register in `Program.cs`:
  ```csharp
  SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());
  ```
  The handler maps `DateOnly` ↔ `DbType.Date` (`SetValue` → `parameter.Value = value.ToDateTime(TimeOnly.MinValue)`;
  `Parse` → `DateOnly.FromDateTime((DateTime)value)`).
  > Dapper 2.1.66 + `Microsoft.Data.SqlClient` 6.0.1 *may* already handle `DateOnly` natively;
  > an explicit handler is harmless either way and is what the convention calls for. **This is
  > runtime behaviour that no unit test in this repo covers** (all tests mock the repository) —
  > it needs a live-DB smoke check via Swagger.
- **`[Hour]` bracketed** — not a T-SQL reserved word, but bracketed for safety/readability.
- **`ListPrice` `decimal(9,0)`** — 0 decimal places; render as an integer currency.
  **`LearningCredit` `decimal(9,1)`** — exactly 1 decimal place.
- **`Outline` / `TowardCertOrExam` are `nvarchar(max)`** — no `StringLength` cap; excluded from
  the keyword filter.
- **No `nchar` columns on Course** → no `RTRIM` in the Course SELECT. (`Certification.Title` is
  the `nchar` one — handled in its lookup.)
- **No computed columns**, no `RowAuditWriter` (that infrastructure does not exist in this
  repo — `sample1.spec.md` references it from a different codebase; ignore).

---

## Frontend Notes

### Angular model (`core/models/course.model.ts`)

```ts
export interface Course {
  pkid: number;
  title: string;
  officialTitle: string | null;
  courseId: string;
  prodCourseId: string;
  friendlyUrl: string;
  displayOrder: number;
  partnerPkid: number;
  partnerName: string;
  courseGroupPkid: number | null;
  courseGroupDescription: string | null;
  publishStatusPkid: number;
  publishStatusDescription: string;
  scheduleOn: string;          // ISO 'yyyy-MM-dd' (DateOnly)
  scheduleOff: string;         // ISO 'yyyy-MM-dd' (DateOnly)
  hour: number;
  listPrice: number;
  learningCredit: number;
  material: string | null;
  objective: string | null;
  target: string | null;
  prerequisites: string | null;
  outline: string | null;
  towardCertOrExam: string | null;
  note: string | null;
  otherInfo: string | null;
  canRepeat: boolean;
  certificationPkids: number[];
  jobCategoryPkids: number[];
}

export interface CourseRequest { /* same minus the 3 nav labels; pkid optional on create */ }

export interface CourseQuery {
  keyword?: string | null;
  partnerPkid?: number | null;
  courseGroupPkid?: number | null;
  publishStatusPkid?: number | null;
  scheduleOnFrom?: string | null;
  scheduleOnTo?: string | null;
  scheduleOffFrom?: string | null;
  scheduleOffTo?: string | null;
  canRepeat?: boolean | null;
}

export interface CertificationLookup { pkid: number; title: string; partnerName: string; label: string; }
export interface JobCategoryLookup   { pkid: number; description: string; }
```

### Service (`core/services/course.service.ts`)

Standard six against `${environment.apiBaseUrl}/courses`, **no `encodeURIComponent`** (int PK).
Plus the five lookup getters. There is **no shared `lookup.service.ts`** in this repo — each
feature service owns its lookup calls (`AppRoleService.getAppUsers()` precedent), so
`CourseService` gets: `getPartners()`, `getCourseGroups()`, `getPublishStatuses()`,
`getCertifications()`, `getJobCategories()`.

### Routes (`app.routes.ts`)

| Path | Component |
|------|-----------|
| `/courses` | `course-list` |
| `/courses/new` | `course-form` (create) |
| `/courses/:id/edit` | `course-form` (edit) |
| `/courses/:id` | `course-detail` |

Register `/new` and `/:id/edit` **before** `/:id` (the existing file's ordering).

### List component (`features/courses/course-list/`)

- `p-table`, sortable + paginated, default sort `displayOrder ASC`. **14 columns** exactly as
  given, plus a row-actions column (檢視 / 編輯 / 刪除):

  | # | Field | Header |
  |---|-------|--------|
  | 1 | `pkid` | 主代碼 |
  | 2 | `displayOrder` | 顯示順序 |
  | 3 | `courseId` | 簡介代碼 |
  | 4 | `prodCourseId` | 科目代碼 |
  | 5 | `title` | 課程名稱 |
  | 6 | `partnerName` → link `/partners/{partnerPkid}` | 原廠 |
  | 7 | `courseGroupDescription` → link `/course-groups/{courseGroupPkid}` (only if non-null) | 課程群組 |
  | 8 | `publishStatusDescription` → link `/publish-statuses/{publishStatusPkid}` | 上架狀態 |
  | 9 | `scheduleOn` \| `date:'yyyy/MM/dd'` | 上架日期 |
  | 10 | `scheduleOff` \| `date:'yyyy/MM/dd'` | 下架日期 |
  | 11 | `hour` | 時數 |
  | 12 | `listPrice` \| `number:'1.0-0'` | 定價 |
  | 13 | `learningCredit` \| `number:'1.1-1'` | 點數 |
  | 14 | `canRepeat` → `pi pi-check` / `pi pi-times` icon | 允許重聽 |

  Sort fields 6–8 are the **label** fields (`partnerName`, …), so `p-table` sorts
  alphabetically on what the user sees.
- **Filter drawer** (`p-drawer`): 關鍵字 text; 原廠 / 課程群組 / 上架狀態 `p-select`
  (`appendTo="body"`, `[showClear]="true"`, `[filter]="true"` — Partner/Certification lists can
  exceed 10 options); 上架日期 from/to + 下架日期 from/to `p-datepicker` pairs; 允許重聽
  tri-state `p-select` (全部 / 是 / 否).
- The three filter lookups load via `forkJoin` on init; **restore saved filters after the
  lookups resolve** so the `p-select`s bind to real options.
- Delete confirm: `確定要刪除主代碼 <b>${item.pkid}</b>「${item.title}」？` → toast the **409**
  ("此課程仍被 FAQ／相關連結／熱門課程參照，無法刪除").

### Detail component (`features/courses/course-detail/`)

Read-only card of all 24 fields, FK values rendered as `routerLink` anchors (Foreign-Primary
Links above). N-N sections render the Certification / JobCategory labels resolved from the two
lookups. **No** Primary-Foreign buttons (deferred). **No** `RowAuditBadgeComponent` (does not
exist in this repo). **No** QR code / print-PDF (sample1 only).

### Form component (`features/courses/course-form/`)

- Reactive Forms; `forkJoin` of **all five** lookups on init; in edit mode chain the
  `getById` and `patchValue` after they resolve.
- Widgets: `p-inputtext` (title, officialTitle, courseId, prodCourseId, friendlyUrl);
  `p-inputnumber` (displayOrder; hour; listPrice `[maxFractionDigits]="0"`; learningCredit
  `[minFractionDigits]="1" [maxFractionDigits]="1"`); `p-select` (partner req, courseGroup
  `[showClear]="true"`, publishStatus req); `p-datepicker` (scheduleOn, scheduleOff);
  `p-textarea` (material, objective, target, prerequisites, outline, towardCertOrExam, note,
  otherInfo — taller rows for the two `max` fields); `p-checkbox`/`p-toggleswitch` (canRepeat);
  `p-multiselect` ×2 (certifications, jobCategories — `optionValue="pkid"`,
  `[maxSelectedLabels]="9999"`, `[filter]="true"`).
- `pkid` is display-only (主代碼) in edit mode, hidden on create (IDENTITY).
- Sticky `p-toolbar` with 儲存 / 取消.

### Date Handling

`DateOnly` crosses the wire as `'yyyy-MM-dd'`. `p-datepicker` binds a `Date`, so convert both
ways:
- **Load**: `new Date(iso + 'T00:00:00')` — parses as **local** midnight. Never bare
  `new Date('2026-01-01')`, which parses as **UTC** midnight and renders as the *previous day*
  for UTC+8 (this machine).
- **Save**: build the string from **local** components —
  `` `${d.getFullYear()}-${pad(d.getMonth()+1)}-${pad(d.getDate())}` ``. **Never**
  `d.toISOString().split('T')[0]` — that shifts to UTC and is off-by-one for UTC+8.
- No `core/utils/date.util.ts` exists yet → **create it** with `toIso(d)` / `fromIso(s)` and use
  it from the form + list filter drawer. (The template's `+ 'Z'` datetime rule does **not**
  apply — `date` columns carry no time component.)

### Special Form Behaviors

- **`ScheduleOff` auto-default**: `sample1.spec.md` sets `ScheduleOff = ScheduleOn + 10 years`
  on `ScheduleOn.valueChanges`. **Not adopted** — it is a business rule from that other
  codebase, not implied by this schema, and it would silently overwrite a user's date. Flag at
  the confirm step if you do want it (it needs `{ emitEvent: false }` and a patch-order caveat
  in edit mode).
- **Cross-field validation**: `ScheduleOff >= ScheduleOn` — a form-level validator + inline
  message (下架日期不可早於上架日期). Not a DB constraint; cheap and prevents obvious bad data.
- No conditional visibility, no edit-only sub-panels.

### Sub-panels (edit mode only)

**N/A.** `sample1.spec.md` lists 課程相關連結 / 推薦課程 inline-edit sub-panels; both belong to
unbuilt features (`CourseRelatedLink`, `CourseRecomm`) and there is no `spec/inline-edit.md` in
this repo. Out of scope.

### Sidebar placement

Nav group **課程管理 Course** — already exists in `app.ts` (`groups` signal) + `app.html`,
holding 合作廠商 Partner and 課程群組 CourseGroup. Add `{ label: '課程 Course', icon: 'pi
pi-book', route: '/courses' }`. Suggested position: **first** in the group (Course is the
sub-system's primary entity; Partner/CourseGroup are its lookups).

### Session Storage Keys

| Key | Contents |
|-----|----------|
| `course-list-filters` | Last query filter values (all 9 fields) |
| `course-list-sort` | `{ sortField, sortOrder }` |
| `course-list-page` | `{ first, rows }` |

Kebab-case, matching `app-role-` / `partner-` / `publish-status-` (the `courseGroup-` key is the
lone camelCase outlier — not copied).

**Incoming cross-entity query params** — the deferred Primary-Foreign buttons on
`partner-detail` / `course-group-detail` are specified to link here as
`/courses?partnerPkid={pkid}` and `/courses?courseGroupPkid={pkid}`. The list should read both
params and let them **override** saved filter state. Cheap to support now; the linking buttons
land with those features.

---

## Files to Create / Modify

### Backend (`CMS.API`) — 9 create, 4 modify

| File | Action |
|------|--------|
| `Models/Course.cs` | create |
| `Models/CourseRequest.cs` | create |
| `Models/CourseQuery.cs` | create |
| `Models/CertificationLookup.cs` | create |
| `Models/JobCategoryLookup.cs` | create |
| `Repositories/ICourseRepository.cs` | create |
| `Repositories/CourseRepository.cs` | create |
| `Controllers/CoursesController.cs` | create |
| `Infrastructure/DateOnlyTypeHandler.cs` | create |
| `Repositories/ILookupRepository.cs` | modify — add `GetCertificationsAsync`, `GetJobCategoriesAsync` |
| `Repositories/LookupRepository.cs` | modify — same two |
| `Controllers/LookupsController.cs` | modify — add `certifications`, `job-categories` routes |
| `Program.cs` | modify — register `ICourseRepository` + `SqlMapper.AddTypeHandler(new DateOnlyTypeHandler())` |

### Frontend (`CMS.NG`) — 15 create, 3 modify

| File | Action |
|------|--------|
| `core/models/course.model.ts` | create |
| `core/services/course.service.ts` | create |
| `core/utils/date.util.ts` | create |
| `features/courses/course-list/` (4 files) | create |
| `features/courses/course-detail/` (4 files) | create |
| `features/courses/course-form/` (4 files) | create |
| `app.routes.ts` | modify — 4 course routes (`/new`, `/:id/edit` before `/:id`) |
| `app.ts` | modify — 課程 Course entry in the 課程管理 Course group |
| `app.html` | modify — same (if the group renders items literally) |

### Tests

| File | Action |
|------|--------|
| `CMS.API.Tests/CoursesControllerTests.cs` | create — list, query filter, get (found + 404), create (201 + 400), update (200 + 404 + 400), delete (204 + 404 + **409** on SqlException 547) |
| `core/services/course.service.spec.ts` | create — URL/verb per method incl. the 5 lookups |
| `features/courses/course-list/course-list.spec.ts` | create — renders, mocked service |
| `features/courses/course-detail/course-detail.spec.ts` | create |
| `features/courses/course-form/course-form.spec.ts` | create — required-field enforcement + date round-trip |

> Backend tests mock `ICourseRepository` (Moq) — no live DB, per CLAUDE.md. Note the 409 test
> needs a `SqlException` with `Number == 547`, which **cannot be constructed directly**
> (internal ctor); check how `PartnersControllerTests` / `CourseGroupsControllerTests` handle
> this and follow suit — if they don't cover 409, that path stays untested at the unit level.

---

## Decisions — Resolved at Build Time

1. **N-N scope** — ✅ **Both** multiselects built (Certification, JobCategory) + 2 new lookups,
   per the AppRole↔AppUser precedent.
2. **Default sort** — ✅ `DisplayOrder ASC, pkid ASC` (template rule + Partner precedent), not
   `sample1.spec.md`'s `CourseId ASC`.
3. **`ScheduleOff` = `ScheduleOn` + 10 years** auto-default — ✅ **not** adopted.
4. **Sidebar position** — ✅ 課程 Course first in 課程管理 Course, above Partner/CourseGroup.
5. **Inferred labels** — the 10 form-only Chinese labels (`OfficialTitle` 正式課程名稱,
   `FriendlyUrl` 友善網址, …) were inferred, not supplied. Revise freely.

## Post-Build Verification Notes

Verified against the live `CMS` database (1084 course rows) via Swagger/curl, not just tests:

- `GET /api/courses` → 200; the three JOINed labels resolve; `DateOnly` serializes as
  `'yyyy-MM-dd'`. **The `DateOnlyTypeHandler` works** — the open question in *Special Column
  Notes* is settled empirically, not assumed.
- `GET /api/courses/{id}` → 200 with the N-N lists populated (`jobCategoryPkids: [1]`).
- `POST /api/courses/query` → 200 for the `DateOnly?` range + FK + bool + CJK-keyword filters,
  confirming Dapper's auto-registered nullable `DateOnly` variant binds correctly.
- `GET /api/lookups/certifications` and `/job-categories` → 200 (the `RTRIM` path runs).
- `GET /api/courses/{missing}` → 404.
- **`ScheduleOff >= ScheduleOn`**: exactly **1 of 1084** existing rows violates it — `pkid 1980`
  (`NINS-1`, a 測試 record, `2023-02-17` → `2013-12-17`). That row cannot be saved through the
  new form/API until its dates are fixed. The rule is not enforced by the DB.
- **`CourseGroup_pkid` is null in 0 of 1084 rows** — the LEFT JOIN / "無" option path is coded
  and unit-tested but never exercised by current production data.
- **Bundle budget**: the initial bundle is 491.50 kB without Course and **508.09 kB** with it,
  crossing Angular's default 500 kB budget by 8.09 kB (a warning; `ng build` still exits 0).
  The app was already at 98% of budget before this feature. Left as-is — raising the budget in
  `angular.json` is a project-policy call, not this feature's to make.
- **Untested path**: the delete **409** (FK 547). `SqlException` has no public constructor, so a
  mocked repo cannot throw a realistic one — the sibling Partner/CourseGroup suites have the
  same gap. Needs a live-DB integration test.
