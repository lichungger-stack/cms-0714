import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { FeaturedPromoItemService } from './featured-promo-item.service';
import {
  FeaturedPromoItem,
  FeaturedPromoItemRequest,
} from '@core/models/featured-promo-item.model';
import { environment } from '@env';

describe('FeaturedPromoItemService', () => {
  let service: FeaturedPromoItemService;
  let httpMock: HttpTestingController;
  const base = `${environment.apiBaseUrl}/featured-promo-items`;
  const lookups = `${environment.apiBaseUrl}/lookups`;

  const sample: FeaturedPromoItem = {
    pkid: 1,
    scheduleOn: '2026-03-16',
    trainingCenterPkid: 1,
    trainingCenterName: '台北',
    slot: 1,
    promotionPkid: 12,
    promoCode: '20251204_SkillTrainAI',
    topic: '成為能AI協作的程式設計師',
    description: '轉職就業養成班，三大主流語言任你選',
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [FeaturedPromoItemService, provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(FeaturedPromoItemService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('getAll issues GET /featured-promo-items', () => {
    service.getAll().subscribe((r) => expect(r.length).toBe(1));
    const req = httpMock.expectOne(base);
    expect(req.request.method).toBe('GET');
    req.flush([sample]);
  });

  it('query issues POST /featured-promo-items/query with the centre + week body', () => {
    const filter = { trainingCenterPkid: 1, weekStart: '2026-03-16' };
    service.query(filter).subscribe((r) => expect(r.length).toBe(1));
    const req = httpMock.expectOne(`${base}/query`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(filter);
    req.flush([sample]);
  });

  it('getById issues GET /featured-promo-items/{id}', () => {
    service.getById(1).subscribe((r) => expect(r.pkid).toBe(1));
    const req = httpMock.expectOne(`${base}/1`);
    expect(req.request.method).toBe('GET');
    req.flush(sample);
  });

  it('create issues POST /featured-promo-items', () => {
    const request: FeaturedPromoItemRequest = {
      pkid: 0,
      scheduleOn: '2026-03-16',
      trainingCenterPkid: 1,
      slot: 1,
      promotionPkid: 12,
      topic: '成為能AI協作的程式設計師',
      description: '轉職就業養成班',
    };
    service.create(request).subscribe();
    const req = httpMock.expectOne(base);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush(sample);
  });

  it('update issues PUT /featured-promo-items with the pkid in the body', () => {
    const request: FeaturedPromoItemRequest = {
      pkid: 1,
      scheduleOn: '2026-03-16',
      trainingCenterPkid: 1,
      slot: 1,
      promotionPkid: 12,
      topic: '主題',
      description: '說明',
    };
    service.update(request).subscribe();
    const req = httpMock.expectOne(base);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body.pkid).toBe(1);
    req.flush(sample);
  });

  it('delete issues DELETE /featured-promo-items/{id}', () => {
    service.delete(1).subscribe();
    const req = httpMock.expectOne(`${base}/1`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });

  it('moveDown issues POST /featured-promo-items/{id}/move-down', () => {
    service.moveDown(1).subscribe();
    const req = httpMock.expectOne(`${base}/1/move-down`);
    expect(req.request.method).toBe('POST');
    req.flush(null);
  });

  it('moveUp issues POST /featured-promo-items/{id}/move-up', () => {
    service.moveUp(1).subscribe();
    const req = httpMock.expectOne(`${base}/1/move-up`);
    expect(req.request.method).toBe('POST');
    req.flush(null);
  });

  it('getTrainingCenters issues GET /lookups/training-centers', () => {
    service.getTrainingCenters().subscribe((r) => expect(r.length).toBe(1));
    const req = httpMock.expectOne(`${lookups}/training-centers`);
    expect(req.request.method).toBe('GET');
    req.flush([{ pkid: 1, name: '台北' }]);
  });

  it('searchPromoCodes issues GET /lookups/promo-codes with the term as a query param', () => {
    service.searchPromoCodes('2025').subscribe((r) => expect(r[0].pkid).toBe(12));
    const req = httpMock.expectOne((r) => r.url === `${lookups}/promo-codes`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('term')).toBe('2025');
    req.flush([
      { pkid: 12, promoCode: '20251204_SkillTrainAI', topic: '主題', description: '說明' },
    ]);
  });

  it('searchPromoCodes sends an empty term rather than omitting it', () => {
    service.searchPromoCodes('').subscribe();
    const req = httpMock.expectOne((r) => r.url === `${lookups}/promo-codes`);
    expect(req.request.params.get('term')).toBe('');
    req.flush([]);
  });
});
