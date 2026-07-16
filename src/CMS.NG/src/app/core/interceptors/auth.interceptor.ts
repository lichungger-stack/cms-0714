import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { environment } from '@env';
import { AuthService } from '@core/services/auth.service';

/**
 * Attaches `Authorization: Bearer <token>` to outgoing API calls.
 *
 * Scoped to `environment.apiBaseUrl` so the token is never sent to a third-party host if one is
 * ever fetched from here. The login call is the one API request with no token to attach anyway,
 * so it needs no special case.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const token = inject(AuthService).accessToken;

  if (!token || !req.url.startsWith(environment.apiBaseUrl)) return next(req);

  return next(req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }));
};
