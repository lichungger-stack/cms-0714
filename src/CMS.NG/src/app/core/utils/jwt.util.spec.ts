import { decodeJwtPayload, rolesFromToken } from './jwt.util';
import { fakeJwt, fakeJwtWithRoles } from '@core/testing/fake-jwt';

describe('jwt.util', () => {
  describe('decodeJwtPayload', () => {
    it('reads the claims out of the payload', () => {
      const payload = decodeJwtPayload(fakeJwt({ userId: 'helen', userName: 'Helen Wang' }));

      expect(payload?.userId).toBe('helen');
      expect(payload?.userName).toBe('Helen Wang');
    });

    it('decodes a non-ASCII userName as UTF-8', () => {
      // Nearly every name in this app is Chinese; a naive atob() would return mojibake here.
      expect(decodeJwtPayload(fakeJwt({ userName: '王小明' }))?.userName).toBe('王小明');
    });

    it('returns null for null, empty and malformed tokens rather than throwing', () => {
      expect(decodeJwtPayload(null)).toBeNull();
      expect(decodeJwtPayload('')).toBeNull();
      expect(decodeJwtPayload('not-a-jwt')).toBeNull();
      expect(decodeJwtPayload('a.b.c')).toBeNull();
    });
  });

  describe('rolesFromToken', () => {
    it('returns every role when the claim is an array', () => {
      expect(rolesFromToken(fakeJwtWithRoles(['Admin', 'Editor']))).toEqual(['Admin', 'Editor']);
    });

    it('wraps a single role claim in an array', () => {
      // The server writes one claim per role and JSON renders a lone one as a bare string, so
      // this is the shape a single-role user actually gets.
      expect(rolesFromToken(fakeJwtWithRoles(['Admin']))).toEqual(['Admin']);
    });

    it('returns an empty array for a token with no roles', () => {
      expect(rolesFromToken(fakeJwtWithRoles([]))).toEqual([]);
    });

    it('returns an empty array for a missing or unreadable token', () => {
      expect(rolesFromToken(null)).toEqual([]);
      expect(rolesFromToken('garbage')).toEqual([]);
    });
  });
});
