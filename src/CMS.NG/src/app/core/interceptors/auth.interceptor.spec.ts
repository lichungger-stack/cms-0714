import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { authInterceptor } from './auth.interceptor';
import { AUTH_PROFILE_KEY } from '@core/services/auth.service';
import { fakeJwtWithRoles } from '@core/testing/fake-jwt';
import { environment } from '@env';

describe('authInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;

  const token = fakeJwtWithRoles(['Admin']);
  const apiUrl = `${environment.apiBaseUrl}/approles`;

  function signIn(): void {
    sessionStorage.setItem(
      AUTH_PROFILE_KEY,
      JSON.stringify({ userId: 'helen', userName: '王小明', accessToken: token }),
    );
  }

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    sessionStorage.clear();
  });

  it('attaches the session token as a Bearer header on API requests', () => {
    signIn();

    http.get(apiUrl).subscribe();

    const req = httpMock.expectOne(apiUrl);
    expect(req.request.headers.get('Authorization')).toBe(`Bearer ${token}`);
    req.flush([]);
  });

  it('attaches the header on every verb, not just GET', () => {
    signIn();

    http.post(`${apiUrl}/query`, {}).subscribe();
    http.delete(`${apiUrl}/Admin`).subscribe();

    for (const req of httpMock.match(() => true)) {
      expect(req.request.headers.get('Authorization')).toBe(`Bearer ${token}`);
      req.flush(null);
    }
  });

  it('sends no Authorization header when session storage has no token', () => {
    http.get(apiUrl).subscribe();

    const req = httpMock.expectOne(apiUrl);
    expect(req.request.headers.has('Authorization')).toBeFalse();
    req.flush([]);
  });

  it('picks up a token stored after the interceptor was created', () => {
    // Reads session storage per request rather than caching at startup — otherwise the first
    // call made right after logging in would go out unauthenticated.
    http.get(apiUrl).subscribe();
    const anonymous = httpMock.expectOne(apiUrl);
    expect(anonymous.request.headers.has('Authorization')).toBeFalse();
    anonymous.flush([]);

    signIn();

    http.get(apiUrl).subscribe();
    const authenticated = httpMock.expectOne(apiUrl);
    expect(authenticated.request.headers.get('Authorization')).toBe(`Bearer ${token}`);
    authenticated.flush([]);
  });

  it('does not leak the token to non-API hosts', () => {
    signIn();

    http.get('https://example.com/thing').subscribe();

    const req = httpMock.expectOne('https://example.com/thing');
    expect(req.request.headers.has('Authorization')).toBeFalse();
    req.flush({});
  });
});
