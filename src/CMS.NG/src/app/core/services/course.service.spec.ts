import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';

import { CourseService } from './course.service';
import { Course, CourseRequest } from '@core/models/course.model';
import { environment } from '@env';

describe('CourseService', () => {
  let service: CourseService;
  let httpMock: HttpTestingController;
  const base = `${environment.apiBaseUrl}/courses`;
  const lookups = `${environment.apiBaseUrl}/lookups`;

  const sample: Course = {
    pkid: 1,
    title: 'Azure 系統管理',
    officialTitle: null,
    courseId: 'AZ-104',
    prodCourseId: 'P-AZ-104',
    friendlyUrl: 'az-104',
    displayOrder: 10,
    partnerPkid: 1,
    partnerName: 'Microsoft',
    courseGroupPkid: 2,
    courseGroupDescription: '微軟認證',
    publishStatusPkid: 1,
    publishStatusDescription: '已上架',
    isPublished: true,
    scheduleOn: '2026-01-01',
    scheduleOff: '2036-01-01',
    hour: 35,
    listPrice: 24000,
    learningCredit: 3.5,
    material: null,
    objective: null,
    target: null,
    prerequisites: null,
    outline: null,
    towardCertOrExam: null,
    note: null,
    otherInfo: null,
    canRepeat: true,
    certificationPkids: [5],
    jobCategoryPkids: [3],
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [CourseService, provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(CourseService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('getAll issues GET /courses', () => {
    service.getAll().subscribe((r) => expect(r.length).toBe(1));
    const req = httpMock.expectOne(base);
    expect(req.request.method).toBe('GET');
    req.flush([sample]);
  });

  it('query issues POST /courses/query with the filter body', () => {
    const filter = { keyword: 'Azure', partnerPkid: 1 };
    service.query(filter).subscribe((r) => expect(r.length).toBe(1));
    const req = httpMock.expectOne(`${base}/query`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(filter);
    req.flush([sample]);
  });

  it('getById issues GET /courses/{id}', () => {
    service.getById(1).subscribe((r) => expect(r.pkid).toBe(1));
    const req = httpMock.expectOne(`${base}/1`);
    expect(req.request.method).toBe('GET');
    req.flush(sample);
  });

  it('create issues POST /courses', () => {
    const request: CourseRequest = { ...sample, pkid: 0 };
    service.create(request).subscribe();
    const req = httpMock.expectOne(base);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush(sample);
  });

  it('update issues PUT /courses', () => {
    const request: CourseRequest = { ...sample };
    service.update(request).subscribe();
    const req = httpMock.expectOne(base);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body.pkid).toBe(1);
    req.flush(sample);
  });

  it('delete issues DELETE /courses/{id}', () => {
    service.delete(1).subscribe();
    const req = httpMock.expectOne(`${base}/1`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });

  it('getPartners issues GET /lookups/partners', () => {
    service.getPartners().subscribe();
    const req = httpMock.expectOne(`${lookups}/partners`);
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('getCourseGroups issues GET /lookups/course-groups', () => {
    service.getCourseGroups().subscribe();
    const req = httpMock.expectOne(`${lookups}/course-groups`);
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('getPublishStatuses issues GET /lookups/publish-statuses', () => {
    service.getPublishStatuses().subscribe();
    const req = httpMock.expectOne(`${lookups}/publish-statuses`);
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('getCertifications issues GET /lookups/certifications', () => {
    service.getCertifications().subscribe();
    const req = httpMock.expectOne(`${lookups}/certifications`);
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('getJobCategories issues GET /lookups/job-categories', () => {
    service.getJobCategories().subscribe();
    const req = httpMock.expectOne(`${lookups}/job-categories`);
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });
});
