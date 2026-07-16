/** Response model for a PublishStatus (mirrors CMS.API PublishStatus). */
export interface PublishStatus {
  /** User-supplied tinyint primary key (NOT an IDENTITY column). */
  pkid: number;
  description: string;
  isDraft: boolean;
  isPublished: boolean;
  isDiscontinued: boolean;
}

/** Write DTO for create / update. `pkid` is immutable in edit mode. */
export interface PublishStatusRequest {
  pkid: number;
  description: string;
  isDraft: boolean;
  isPublished: boolean;
  isDiscontinued: boolean;
}

/** Search DTO for the list filter drawer. */
export interface PublishStatusQuery {
  keyword?: string | null;
  isDraft?: boolean | null;
  isPublished?: boolean | null;
  isDiscontinued?: boolean | null;
}

/** Slim PublishStatus lookup row for FK dropdowns (GET /api/lookups/publish-statuses). */
export interface PublishStatusLookup {
  pkid: number;
  description: string;
}
