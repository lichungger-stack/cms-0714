import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService, LOGIN_URL } from '@core/services/auth.service';

/**
 * Signs the user out when the API rejects the token — an expired or revoked token otherwise leaves
 * the app looking signed in while every call fails.
 *
 * The error is rethrown, not swallowed: callers still get to show their own failure message.
 */
export const unauthorizedInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  return next(req).pipe(
    catchError((error: unknown) => {
      // A 401 from the login call is a wrong password, not an expired session. Redirecting on it
      // would bounce the login page off itself and destroy the error the user needs to see.
      if (error instanceof HttpErrorResponse && error.status === 401 && !req.url.startsWith(LOGIN_URL)) {
        auth.clearSession();
        router.navigate(['/login'], { queryParams: { returnUrl: router.url } });
      }
      return throwError(() => error);
    }),
  );
};
