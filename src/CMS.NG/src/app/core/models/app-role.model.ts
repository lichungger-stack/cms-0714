/** Response model for an AppRole (mirrors CMS.API AppRole). */
export interface AppRole {
  pkid: number;
  roleId: string;
  roleName: string;
  permissionLevel: number;
  description: string | null;
  userCount: number;
  /** Assigned user ids (populated on GET by id). */
  userIds: string[];
}

/** Write DTO for create / update. */
export interface AppRoleRequest {
  roleId: string;
  roleName: string;
  permissionLevel: number;
  description: string | null;
  userIds: string[];
}

/** Search DTO for the list filter drawer. */
export interface AppRoleQuery {
  keyword?: string | null;
  permissionLevel?: number | null;
}

/** Slim AppUser lookup row for the user multiselect. */
export interface AppUserLookup {
  userId: string;
  userName: string;
  label: string;
}
