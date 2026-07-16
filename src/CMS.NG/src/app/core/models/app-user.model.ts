/**
 * Response model for an AppUser (mirrors CMS.API AppUser).
 * Note: PasswordHash is a backend-only column and never appears here.
 */
export interface AppUser {
  pkid: number;
  userId: string;
  userName: string;
  isActive: boolean;
  /** ISO datetime (Kind=Unspecified from Dapper) — append 'Z' before formatting. */
  passwordUpdatedTime: string | null;
  roleCount: number;
  /** Assigned role ids (populated on GET by id). */
  roleIds: string[];
}

/** Write DTO for create / update. No password field — the server manages it. */
export interface AppUserRequest {
  userId: string;
  userName: string;
  isActive: boolean;
  roleIds: string[];
}

/** Search DTO for the list filter drawer. */
export interface AppUserQuery {
  keyword?: string | null;
  isActive?: boolean | null;
}

/** Slim AppRole lookup row for the role multiselect. */
export interface AppRoleLookup {
  roleId: string;
  roleName: string;
  label: string;
}
