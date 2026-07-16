/**
 * Reads claims out of a JWT the API issued.
 *
 * The payload is base64url — signed, but **not** encrypted — so the client can read it without a
 * round trip. Nothing here verifies the signature, and nothing here can: the key never leaves the
 * server. So treat every value below as display/menu state only. The API re-validates the token on
 * every request, which is what actually keeps a forged payload from getting anything.
 */

/** The claims `JwtTokenFactory` writes. `role` is absent / a string / an array for 0 / 1 / n roles. */
export interface JwtPayload {
  sub?: string;
  jti?: string;
  userId?: string;
  userName?: string;
  role?: string | string[];
  nbf?: number;
  exp?: number;
}

/** Decodes the payload, or null if the token is missing or not a readable JWT. */
export function decodeJwtPayload(token: string | null | undefined): JwtPayload | null {
  if (!token) return null;

  const payload = token.split('.')[1];
  if (!payload) return null;

  try {
    return JSON.parse(base64UrlDecode(payload)) as JwtPayload;
  } catch {
    // Malformed or truncated token — indistinguishable from "not signed in" for our purposes.
    return null;
  }
}

/**
 * Every role id in the token, as a list regardless of how many there are.
 *
 * The server writes one `role` claim per RoleId, and JSON collapses a single repeated claim to a
 * bare string rather than a one-element array — so a user with exactly one role would break a
 * naive `payload.role.includes(...)`.
 */
export function rolesFromToken(token: string | null | undefined): string[] {
  const role = decodeJwtPayload(token)?.role;
  if (role === undefined) return [];
  return Array.isArray(role) ? role : [role];
}

function base64UrlDecode(value: string): string {
  const base64 = value.replace(/-/g, '+').replace(/_/g, '/');
  const padded = base64.padEnd(base64.length + ((4 - (base64.length % 4)) % 4), '=');

  // atob yields one char per byte, so decode those bytes as UTF-8 rather than using the string
  // directly — userName is Chinese in this app and would otherwise come back mojibake.
  const bytes = Uint8Array.from(atob(padded), (c) => c.charCodeAt(0));
  return new TextDecoder().decode(bytes);
}
