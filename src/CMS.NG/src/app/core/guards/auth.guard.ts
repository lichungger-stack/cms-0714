import { CanActivateFn, Router } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from '@core/services/auth.service';

/**
 * Blocks the app shell's routes unless a token is in session storage, sending the user to the
 * login page with the attempted URL so it can be replayed after signing in.
 *
 * This only checks that a token is *present* — it is not a security boundary, and cannot be one:
 * the client can't verify a signature or trust an expiry. The API is what enforces access; a
 * tampered-with session storage buys nothing but a page that 401s on its first call.
 */
export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (auth.isAuthenticated()) return true;

  // A UrlTree rather than a navigate() + false: it cancels this navigation and starts the
  // redirect as one atomic result.
  return router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
};
