/**
 * Test-only helper: builds a JWT with a real base64url payload and a dummy signature.
 *
 * Nothing on the client verifies signatures, so an unsigned token exercises every client-side
 * path (decoding claims, the interceptor, the guard) exactly as a real one would. The *server*
 * side of that contract is covered by CMS.API.Tests/AuthorizationTests.
 */
export function fakeJwt(payload: Record<string, unknown>): string {
  return `${base64Url({ alg: 'HS256', typ: 'JWT' })}.${base64Url(payload)}.fake-signature`;
}

/** A token carrying one `role` claim per id — the shape JwtTokenFactory writes. */
export function fakeJwtWithRoles(roles: string[], userId = 'helen', userName = '王小明'): string {
  return fakeJwt({
    sub: userId,
    userId,
    userName,
    // JSON collapses a single repeated claim to a bare string, exactly as the server's serializer
    // does — so a one-role token here is genuinely the awkward shape, not an array of one.
    ...(roles.length === 0 ? {} : { role: roles.length === 1 ? roles[0] : roles }),
  });
}

function base64Url(value: unknown): string {
  const bytes = new TextEncoder().encode(JSON.stringify(value));
  const binary = String.fromCharCode(...bytes);
  return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}
