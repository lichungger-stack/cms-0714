import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';

import { authGuard } from './auth.guard';
import { AUTH_PROFILE_KEY } from '@core/services/auth.service';
import { fakeJwtWithRoles } from '@core/testing/fake-jwt';

describe('authGuard', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
  });

  afterEach(() => sessionStorage.clear());

  /** Runs the guard in an injection context, as the router would. */
  function runGuard(url: string): boolean | UrlTree {
    const state = { url } as RouterStateSnapshot;
    return TestBed.runInInjectionContext(
      () => authGuard({} as ActivatedRouteSnapshot, state),
    ) as boolean | UrlTree;
  }

  function signIn(): void {
    sessionStorage.setItem(
      AUTH_PROFILE_KEY,
      JSON.stringify({ userId: 'helen', userName: '王小明', accessToken: fakeJwtWithRoles(['Admin']) }),
    );
  }

  it('redirects to /login when session storage has no token', () => {
    const result = runGuard('/app-roles');

    expect(result instanceof UrlTree).toBeTrue();
    expect((result as UrlTree).toString()).toContain('/login');
  });

  it('carries the attempted URL through as returnUrl', () => {
    const result = runGuard('/courses/42/edit') as UrlTree;

    expect(result.queryParams['returnUrl']).toBe('/courses/42/edit');
  });

  it('allows the route when a token is present', () => {
    signIn();

    expect(runGuard('/app-roles')).toBeTrue();
  });

  it('redirects again once the session is cleared', () => {
    signIn();
    expect(runGuard('/app-roles')).toBeTrue();

    sessionStorage.clear();

    // Re-reads storage per activation rather than trusting a value cached at startup.
    expect(runGuard('/app-roles') instanceof UrlTree).toBeTrue();
  });
});
