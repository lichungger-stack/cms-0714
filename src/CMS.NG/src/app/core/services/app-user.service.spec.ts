import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';

import { AppUserService } from './app-user.service';
import { AppUser, AppUserRequest } from '@core/models/app-user.model';
import { environment } from '@env';

describe('AppUserService', () => {
  let service: AppUserService;
  let httpMock: HttpTestingController;
  const base = `${environment.apiBaseUrl}/appusers`;

  const sample: AppUser = {
    pkid: 1,
    userId: 'helen',
    userName: 'Helen Wang',
    isActive: true,
    passwordUpdatedTime: '2026-06-04T12:49:14',
    roleCount: 2,
    roleIds: ['Admin'],
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [AppUserService, provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AppUserService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('getAll issues GET /appusers', () => {
    service.getAll().subscribe((r) => expect(r.length).toBe(1));
    const req = httpMock.expectOne(base);
    expect(req.request.method).toBe('GET');
    req.flush([sample]);
  });

  it('query issues POST /appusers/query with the filter body', () => {
    const filter = { keyword: 'hel', isActive: true };
    service.query(filter).subscribe((r) => expect(r.length).toBe(1));
    const req = httpMock.expectOne(`${base}/query`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(filter);
    req.flush([sample]);
  });

  it('getById encodes the userId in the URL', () => {
    service.getById('a/b').subscribe((r) => expect(r.userId).toBe('helen'));
    const req = httpMock.expectOne(`${base}/a%2Fb`);
    expect(req.request.method).toBe('GET');
    req.flush(sample);
  });

  it('create issues POST /appusers', () => {
    const request: AppUserRequest = {
      userId: 'newbie',
      userName: 'New Bie',
      isActive: true,
      roleIds: [],
    };
    service.create(request).subscribe();
    const req = httpMock.expectOne(base);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush(sample);
  });

  it('update issues PUT /appusers', () => {
    const request: AppUserRequest = {
      userId: 'helen',
      userName: 'Helen Wang',
      isActive: true,
      roleIds: ['Admin'],
    };
    service.update(request).subscribe();
    const req = httpMock.expectOne(base);
    expect(req.request.method).toBe('PUT');
    req.flush(sample);
  });

  it('delete issues DELETE /appusers/{id} (encoded)', () => {
    service.delete('a/b').subscribe();
    const req = httpMock.expectOne(`${base}/a%2Fb`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });

  it('resetPassword issues POST /appusers/{id}/reset-password (encoded)', () => {
    service.resetPassword('a/b').subscribe();
    const req = httpMock.expectOne(`${base}/a%2Fb/reset-password`);
    expect(req.request.method).toBe('POST');
    req.flush(null);
  });

  it('getAppRoles issues GET /lookups/app-roles', () => {
    service.getAppRoles().subscribe((r) => expect(r.length).toBe(1));
    const req = httpMock.expectOne(`${environment.apiBaseUrl}/lookups/app-roles`);
    expect(req.request.method).toBe('GET');
    req.flush([{ roleId: 'Admin', roleName: 'Administrator', label: 'Administrator (Admin)' }]);
  });
});
