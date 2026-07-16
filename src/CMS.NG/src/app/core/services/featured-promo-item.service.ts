import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '@env';
import {
  FeaturedPromoItem,
  FeaturedPromoItemQuery,
  FeaturedPromoItemRequest,
  PromoCodeLookup,
} from '@core/models/featured-promo-item.model';
import { TrainingCenterLookup } from '@core/models/training-center.model';

@Injectable({ providedIn: 'root' })
export class FeaturedPromoItemService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/featured-promo-items`;
  private readonly lookupsUrl = `${environment.apiBaseUrl}/lookups`;

  /** GET /api/featured-promo-items — all items. */
  getAll(): Observable<FeaturedPromoItem[]> {
    return this.http.get<FeaturedPromoItem[]>(this.baseUrl);
  }

  /** POST /api/featured-promo-items/query — one centre, one Monday–Sunday week. */
  query(query: FeaturedPromoItemQuery): Observable<FeaturedPromoItem[]> {
    return this.http.post<FeaturedPromoItem[]>(`${this.baseUrl}/query`, query);
  }

  /** GET /api/featured-promo-items/{id}. */
  getById(pkid: number): Observable<FeaturedPromoItem> {
    return this.http.get<FeaturedPromoItem>(`${this.baseUrl}/${pkid}`);
  }

  /** POST /api/featured-promo-items — create (409 if the date/centre/slot cell is taken). */
  create(request: FeaturedPromoItemRequest): Observable<FeaturedPromoItem> {
    return this.http.post<FeaturedPromoItem>(this.baseUrl, request);
  }

  /** PUT /api/featured-promo-items — update (pkid carried in the body). */
  update(request: FeaturedPromoItemRequest): Observable<FeaturedPromoItem> {
    return this.http.put<FeaturedPromoItem>(this.baseUrl, request);
  }

  /** DELETE /api/featured-promo-items/{id}. */
  delete(pkid: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${pkid}`);
  }

  /** POST /api/featured-promo-items/{id}/move-down — the board's `+` action (slot 1 → 2). */
  moveDown(pkid: number): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${pkid}/move-down`, {});
  }

  /** POST /api/featured-promo-items/{id}/move-up — the board's `--` action (slot 2 → 1). */
  moveUp(pkid: number): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${pkid}/move-up`, {});
  }

  // ---- Lookups (this repo has no shared lookup service; each feature owns its calls) ----

  /** GET /api/lookups/training-centers — the board's tabs. */
  getTrainingCenters(): Observable<TrainingCenterLookup[]> {
    return this.http.get<TrainingCenterLookup[]>(`${this.lookupsUrl}/training-centers`);
  }

  /**
   * GET /api/lookups/promo-codes?term=… — PromoCode autocomplete. Searching server-side (rather
   * than filtering a full list client-side, as the other lookups do) keeps the unbounded
   * Promotion2 table off the wire.
   */
  searchPromoCodes(term: string): Observable<PromoCodeLookup[]> {
    return this.http.get<PromoCodeLookup[]>(`${this.lookupsUrl}/promo-codes`, {
      params: new HttpParams().set('term', term),
    });
  }
}
