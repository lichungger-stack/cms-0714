/** Credentials posted to POST /api/Auth/login. */
export interface LoginRequest {
  userId: string;
  password: string;
}

/**
 * The whole login response, and the whole of what is kept in session storage.
 * The API deliberately returns nothing else — roles are not a property here; they ride in the
 * token's claims and are read back with `rolesFromToken` (see `@core/utils/jwt.util`).
 */
export interface AuthProfile {
  userId: string;
  userName: string;
  accessToken: string;
}

/**
 * The body of PUT /api/Auth/profile.
 *
 * `userName` is the only field, and must stay that way. The server takes the user to rename from
 * the JWT and ignores anything else in the body, so a `userId` here would not do what its presence
 * implies — it would read as though the client can choose whose profile it edits. Roles are absent
 * for the same reason: they are not editable here.
 */
export interface UpdateProfileRequest {
  userName: string;
}

/** The result of PUT /api/Auth/profile: the caller's identity, with `userName` as stored (trimmed). */
export interface ProfileResponse {
  userId: string;
  userName: string;
}

/**
 * The body of POST /api/Auth/change-password.
 *
 * No `userId`, exactly as in `UpdateProfileRequest` and for the same reason: the server takes the
 * user from the JWT, so a `userId` here would read as though the client can choose whose password
 * it changes.
 *
 * These are the plaintext passwords the user typed. **Nothing here is hashed and nothing hashed
 * comes back** — the endpoint answers 204 with no body at all. Hashing belongs to the server: a
 * digest computed here would simply *become* the password, replayable by anyone who intercepted
 * it, while adding no protection the transport does not already give.
 */
export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  /** Re-typed. The form checks this too; the server checks it again, and is the one that decides. */
  confirmNewPassword: string;
}
