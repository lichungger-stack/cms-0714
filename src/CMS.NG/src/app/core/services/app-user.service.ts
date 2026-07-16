import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '@env';
import {
  AppUser,
  AppUserQuery,
  AppUserRequest,
  AppRoleLookup,
} from '@core/models/app-user.model';

@Injectable({ providedIn: 'root' })
export class AppUserService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/appusers`;

  /** GET /api/appusers — all users. */
  getAll(): Observable<AppUser[]> {
    return this.http.get<AppUser[]>(this.baseUrl);
  }

  /** POST /api/appusers/query — filtered search. */
  query(query: AppUserQuery): Observable<AppUser[]> {
    return this.http.post<AppUser[]>(`${this.baseUrl}/query`, query);
  }

  /** GET /api/appusers/{id} — single user including assigned roles. */
  getById(userId: string): Observable<AppUser> {
    return this.http.get<AppUser>(`${this.baseUrl}/${encodeURIComponent(userId)}`);
  }

  /** POST /api/appusers — create. */
  create(request: AppUserRequest): Observable<AppUser> {
    return this.http.post<AppUser>(this.baseUrl, request);
  }

  /** PUT /api/appusers — update (UserId carried in the body). */
  update(request: AppUserRequest): Observable<AppUser> {
    return this.http.put<AppUser>(this.baseUrl, request);
  }

  /** DELETE /api/appusers/{id}. */
  delete(userId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${encodeURIComponent(userId)}`);
  }

  /** POST /api/appusers/{id}/reset-password — reset to the system default password. */
  resetPassword(userId: string): Observable<void> {
    return this.http.post<void>(
      `${this.baseUrl}/${encodeURIComponent(userId)}/reset-password`,
      {},
    );
  }

  /** GET /api/lookups/app-roles — role options for the multiselect. */
  getAppRoles(): Observable<AppRoleLookup[]> {
    return this.http.get<AppRoleLookup[]>(`${environment.apiBaseUrl}/lookups/app-roles`);
  }
}
