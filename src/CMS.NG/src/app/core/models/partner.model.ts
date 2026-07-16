/** Response model for a Partner (mirrors CMS.API Partner). */
export interface Partner {
  /** smallint IDENTITY primary key (server-assigned). */
  pkid: number;
  name: string;
  appKey: string;
  nameOnPartnerMenu: string;
  nameOnCourseDetailPage: string;
  displayOrder: number;
  imageFilename: string | null;
}

/** Write DTO for create / update. `pkid` is server-assigned on create, immutable on edit. */
export interface PartnerRequest {
  pkid: number;
  name: string;
  appKey: string;
  nameOnPartnerMenu: string;
  nameOnCourseDetailPage: string;
  displayOrder: number;
  imageFilename: string | null;
}

/** Search DTO for the list filter drawer. */
export interface PartnerQuery {
  keyword?: string | null;
}

/** Slim Partner lookup row for FK dropdowns (GET /api/lookups/partners). */
export interface PartnerLookup {
  pkid: number;
  name: string;
}
