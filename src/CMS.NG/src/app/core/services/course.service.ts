import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '@env';
import {
  CertificationLookup,
  Course,
  CourseQuery,
  CourseRequest,
  JobCategoryLookup,
} from '@core/models/course.model';
import { PartnerLookup } from '@core/models/partner.model';
import { CourseGroupLookup } from '@core/models/course-group.model';
import { PublishStatusLookup } from '@core/models/publish-status.model';

@Injectable({ providedIn: 'root' })
export class CourseService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/courses`;
  private readonly lookupsUrl = `${environment.apiBaseUrl}/lookups`;

  /** GET /api/courses — all courses. */
  getAll(): Observable<Course[]> {
    return this.http.get<Course[]>(this.baseUrl);
  }

  /** POST /api/courses/query — filtered search. */
  query(query: CourseQuery): Observable<Course[]> {
    return this.http.post<Course[]>(`${this.baseUrl}/query`, query);
  }

  /** GET /api/courses/{id} — single course including its N-N pkid lists. */
  getById(pkid: number): Observable<Course> {
    return this.http.get<Course>(`${this.baseUrl}/${pkid}`);
  }

  /** POST /api/courses — create. */
  create(request: CourseRequest): Observable<Course> {
    return this.http.post<Course>(this.baseUrl, request);
  }

  /** PUT /api/courses — update (pkid carried in the body). */
  update(request: CourseRequest): Observable<Course> {
    return this.http.put<Course>(this.baseUrl, request);
  }

  /** DELETE /api/courses/{id}. */
  delete(pkid: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${pkid}`);
  }

  /**
   * GET /api/courses/{id}/pdf — the external-facing one-pager as a PDF blob.
   * Built off `apiBaseUrl` so `authInterceptor` attaches the Bearer token; an absolute/other-host
   * URL would go out tokenless → 401 → the session is cleared.
   */
  getPdfBlob(pkid: number): Observable<Blob> {
    return this.http.get(`${this.baseUrl}/${pkid}/pdf`, { responseType: 'blob' });
  }

  // ---- Lookups (this repo has no shared lookup service; each feature owns its calls) ----

  /** GET /api/lookups/partners — 原廠 dropdown options. */
  getPartners(): Observable<PartnerLookup[]> {
    return this.http.get<PartnerLookup[]>(`${this.lookupsUrl}/partners`);
  }

  /** GET /api/lookups/course-groups — 課程群組 dropdown options. */
  getCourseGroups(): Observable<CourseGroupLookup[]> {
    return this.http.get<CourseGroupLookup[]>(`${this.lookupsUrl}/course-groups`);
  }

  /** GET /api/lookups/publish-statuses — 上架狀態 dropdown options. */
  getPublishStatuses(): Observable<PublishStatusLookup[]> {
    return this.http.get<PublishStatusLookup[]>(`${this.lookupsUrl}/publish-statuses`);
  }

  /** GET /api/lookups/certifications — 認證 multiselect options. */
  getCertifications(): Observable<CertificationLookup[]> {
    return this.http.get<CertificationLookup[]>(`${this.lookupsUrl}/certifications`);
  }

  /** GET /api/lookups/job-categories — 職務類別 multiselect options. */
  getJobCategories(): Observable<JobCategoryLookup[]> {
    return this.http.get<JobCategoryLookup[]>(`${this.lookupsUrl}/job-categories`);
  }
}
