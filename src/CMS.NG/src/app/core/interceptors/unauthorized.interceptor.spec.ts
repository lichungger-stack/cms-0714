import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { provideRouter } from '@angular/router';

import { unauthorizedInterceptor } from './unauthorized.interceptor';
import { AUTH_PROFILE_KEY, LOGIN_URL } from '@core/services/auth.service';
import { fakeJwtWithRoles } from '@core/testing/fake-jwt';
import { environment } from '@env';

describe('unauthorizedInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let router: Router;

  const apiUrl = `${environment.apiBaseUrl}/approles`;

  function signIn(): void {
    sessionStorage.setItem(
      AUTH_PROFILE_KEY,
      JSON.stringify({ userId: 'helen', userName: '王小明', accessToken: fakeJwtWithRoles(['Admin']) }),
    );
  }

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([unauthorizedInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    spyOn(router, 'navigate');
  });

  afterEach(() => {
    httpMock.verify();
    sessionStorage.clear();
  });

  it('clears session storage and redirects to /login on a 401', () => {
    signIn();
    sessionStorage.setItem('app-role-list-filters', '{"keyword":"x"}');

    http.get(apiUrl).subscribe({ error: () => {} });
    httpMock.expectOne(apiUrl).flush('', { status: 401, statusText: 'Unauthorized' });

    expect(sessionStorage.getItem(AUTH_PROFILE_KEY)).toBeNull();
    expect(sessionStorage.getItem('app-role-list-filters')).toBeNull();
    expect(sessionStorage.length).toBe(0);
    expect(router.navigate).toHaveBeenCalledWith(['/login'], jasmine.objectContaining({
      queryParams: jasmine.objectContaining({ returnUrl: jasmine.any(String) }),
    }));
  });

  it('rethrows the 401 so the caller can still react', () => {
    signIn();
    let caught: unknown;

    http.get(apiUrl).subscribe({ error: (err: unknown) => (caught = err) });
    httpMock.expectOne(apiUrl).flush('', { status: 401, statusText: 'Unauthorized' });

    expect(caught).toBeTruthy();
  });

  it('leaves the session alone on a failed login', () => {
    // A 401 from the login endpoint means "wrong password", not "session expired". Redirecting
    // would bounce the login page off itself and wipe the error the user needs to read.
    http.post(LOGIN_URL, { userId: 'helen', password: 'wrong' }).subscribe({ error: () => {} });
    httpMock.expectOne(LOGIN_URL).flush('Invalid credentials.', {
      status: 401,
      statusText: 'Unauthorized',
    });

    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('ignores non-401 failures', () => {
    signIn();

    http.get(apiUrl).subscribe({ error: () => {} });
    httpMock.expectOne(apiUrl).flush('', { status: 500, statusText: 'Server Error' });

    // A server blowing up must not sign the user out.
    expect(sessionStorage.getItem(AUTH_PROFILE_KEY)).not.toBeNull();
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('leaves a successful response untouched', () => {
    signIn();
    let body: unknown;

    http.get(apiUrl).subscribe((r) => (body = r));
    httpMock.expectOne(apiUrl).flush([{ roleId: 'Admin' }]);

    expect(body).toEqual([{ roleId: 'Admin' }]);
    expect(router.navigate).not.toHaveBeenCalled();
  });
});
