/** Response model for a CourseGroup (mirrors CMS.API CourseGroup). */
export interface CourseGroup {
  /** smallint IDENTITY primary key (server-assigned). */
  pkid: number;
  description: string;
}

/** Write DTO for create / update. `pkid` is server-assigned on create, immutable on edit. */
export interface CourseGroupRequest {
  pkid: number;
  description: string;
}

/** Search DTO for the list filter drawer. */
export interface CourseGroupQuery {
  keyword?: string | null;
}

/** Slim CourseGroup lookup row for FK dropdowns (GET /api/lookups/course-groups). */
export interface CourseGroupLookup {
  pkid: number;
  description: string;
}
