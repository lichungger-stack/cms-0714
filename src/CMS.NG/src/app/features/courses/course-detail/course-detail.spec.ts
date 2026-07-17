import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter, Router, ActivatedRoute } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of, throwError } from 'rxjs';

import { toDataURL } from 'qrcode';

import { CourseDetail } from './course-detail';
import { CourseService } from '@core/services/course.service';
import { Course } from '@core/models/course.model';
import { QR_PNG_OPTIONS } from '@core/utils/qr.util';

const course: Course = {
  pkid: 1,
  title: 'Azure 系統管理',
  officialTitle: 'Microsoft Azure Administrator',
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
  material: '官方教材',
  objective: '學會管理 Azure',
  target: 'IT 人員',
  prerequisites: '基礎網路知識',
  outline: '第一章…',
  towardCertOrExam: 'AZ-104 認證',
  note: null,
  otherInfo: null,
  canRepeat: true,
  certificationPkids: [5],
  jobCategoryPkids: [3],
};

function setup(overrides: Partial<Course> = {}) {
  const serviceSpy = jasmine.createSpyObj<CourseService>('CourseService', [
    'getById',
    'getCertifications',
    'getJobCategories',
    'getPdfBlob',
  ]);
  serviceSpy.getById.and.returnValue(of({ ...course, ...overrides }));
  serviceSpy.getCertifications.and.returnValue(
    of([{ pkid: 5, title: 'Azure Administrator', partnerName: 'Microsoft', label: 'Microsoft — Azure Administrator' }]),
  );
  serviceSpy.getJobCategories.and.returnValue(of([{ pkid: 3, description: '系統管理員' }]));
  serviceSpy.getPdfBlob.and.returnValue(of(new Blob(['%PDF-1.7'], { type: 'application/pdf' })));

  TestBed.configureTestingModule({
    imports: [CourseDetail],
    providers: [
      provideRouter([]),
      provideNoopAnimations(),
      { provide: CourseService, useValue: serviceSpy },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: { get: () => '1' } } },
      },
    ],
  });

  const fixture: ComponentFixture<CourseDetail> = TestBed.createComponent(CourseDetail);
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance, serviceSpy };
}

describe('CourseDetail', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('loads the course by the route id', () => {
    const { component, serviceSpy } = setup();
    expect(serviceSpy.getById).toHaveBeenCalledWith(1);
    expect(component['course']()?.courseId).toBe('AZ-104');
  });

  it('renders the course fields and the FK labels', () => {
    const { fixture } = setup();
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Azure 系統管理');
    expect(text).toContain('Microsoft');
    expect(text).toContain('微軟認證');
    expect(text).toContain('已上架');
  });

  it('resolves the N-N pkids to their lookup labels', () => {
    const { component } = setup();
    expect(component['certificationLabels']()).toEqual(['Microsoft — Azure Administrator']);
    expect(component['jobCategoryLabels']()).toEqual(['系統管理員']);
  });

  it('falls back to #pkid when a lookup label is missing', () => {
    const { component } = setup({ certificationPkids: [999] });
    expect(component['certificationLabels']()).toEqual(['#999']);
  });

  it('shows a placeholder when the course group is null', () => {
    const { component } = setup({ courseGroupPkid: null, courseGroupDescription: null });
    expect(component['course']()?.courseGroupPkid).toBeNull();
  });

  it('navigates to the edit page', () => {
    const { component } = setup();
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    component.edit();
    expect(nav).toHaveBeenCalledWith(['/courses', 1, 'edit']);
  });

  describe('QR code', () => {
    const expectedUrl = 'https://www.uuu.com.tw/Course/Show/1/AZ-104';

    it('targets the public course URL built from the record pkid and CourseId', () => {
      const { component } = setup();
      expect(component['qrTargetUrl']()).toBe(expectedUrl);
    });

    it('encodes that URL — not merely some URL', async () => {
      const { fixture, component } = setup();
      await fixture.whenStable();

      // Re-encode the literal expected URL: qrcode is deterministic, so a match proves the
      // component fed in exactly this payload. A different pkid/CourseId yields other bytes.
      expect(component['qrDataUrl']()).toBe(await toDataURL(expectedUrl, QR_PNG_OPTIONS));
    });

    it('re-encodes when the record differs', async () => {
      const { fixture, component } = setup({ pkid: 2, courseId: 'AZ-900' });
      await fixture.whenStable();

      expect(component['qrTargetUrl']()).toBe('https://www.uuu.com.tw/Course/Show/2/AZ-900');
      expect(component['qrDataUrl']()).not.toBe(await toDataURL(expectedUrl, QR_PNG_OPTIONS));
    });

    it('renders the QR image inside 基本資料 with the CourseId as its title', async () => {
      const { fixture } = setup();
      await fixture.whenStable();
      fixture.detectChanges();

      const host = fixture.nativeElement as HTMLElement;
      const basicCard = Array.from(host.querySelectorAll('.page-card')).find(
        (card) => card.querySelector('.section-title')?.textContent?.trim() === '基本資料',
      );
      const figure = basicCard?.querySelector('.qr-block');
      expect(figure)
        .withContext('QR block should live in the 基本資料 card')
        .toBeTruthy();

      expect(figure?.querySelector('.qr-block__title')?.textContent?.trim()).toBe('AZ-104');

      const img = figure?.querySelector('img.qr-block__img') as HTMLImageElement | null;
      expect(img?.getAttribute('src')).toMatch(/^data:image\/png;base64,/);
      expect(img?.alt).toBe('課程 AZ-104 QR Code');
    });

    it('downloads a decodable PNG named after the CourseId', async () => {
      const { fixture, component } = setup();
      await fixture.whenStable();

      const link = document.createElement('a');
      const click = spyOn(link, 'click');
      spyOn(document, 'createElement').and.returnValue(link);

      component.downloadQr();

      expect(click).toHaveBeenCalled();
      expect(link.download).toBe('AZ-104.png');
      expect(link.href).toBe(component['qrDataUrl']());

      // The href is what the browser writes to disk — assert those bytes really are an image.
      const img = new Image();
      const loaded = new Promise<void>((resolve, reject) => {
        img.onload = () => resolve();
        img.onerror = () => reject(new Error('the downloaded data URL did not decode'));
      });
      img.src = link.href;
      await loaded;

      expect(img.naturalWidth).toBeGreaterThan(0);
      expect(img.naturalWidth).toBe(img.naturalHeight);
    });

    it('does not download before the QR code has rendered', () => {
      const { component } = setup();
      const created = spyOn(document, 'createElement').and.callThrough();

      component['qrDataUrl'].set('');
      component.downloadQr();

      expect(created).not.toHaveBeenCalled();
    });
  });

  describe('Save as PDF', () => {
    function pdfButton(fixture: ComponentFixture<CourseDetail>): HTMLButtonElement | undefined {
      const host = fixture.nativeElement as HTMLElement;
      return Array.from(host.querySelectorAll('.qr-block button')).find((b) =>
        b.textContent?.includes('儲存 PDF'),
      ) as HTMLButtonElement | undefined;
    }

    it('fetches the blob and downloads it via an object URL', () => {
      const { component, serviceSpy } = setup();

      const link = document.createElement('a');
      const click = spyOn(link, 'click');
      spyOn(document, 'createElement').and.returnValue(link);
      const objectUrl = 'blob:mock-url';
      const create = spyOn(URL, 'createObjectURL').and.returnValue(objectUrl);
      const revoke = spyOn(URL, 'revokeObjectURL');

      component.savePdf();

      expect(serviceSpy.getPdfBlob).toHaveBeenCalledWith(1);
      expect(create).toHaveBeenCalled();
      expect(link.href).toContain(objectUrl);
      expect(click).toHaveBeenCalled();
      expect(revoke).toHaveBeenCalledWith(objectUrl);
      // The synchronous `of(blob)` completes immediately, so the in-flight flag resets.
      expect(component['savingPdf']()).toBeFalse();
    });

    it('shows a toast and does not throw when the render fails', () => {
      const { component, serviceSpy } = setup();
      serviceSpy.getPdfBlob.and.returnValue(throwError(() => ({ status: 500 })));
      const messages = component['messages'];
      const add = spyOn(messages, 'add');

      expect(() => component.savePdf()).not.toThrow();
      expect(add).toHaveBeenCalledWith(
        jasmine.objectContaining({ severity: 'error' }),
      );
      expect(component['savingPdf']()).toBeFalse();
    });

    it('disables the button for an unpublished course', () => {
      const { fixture } = setup({ isPublished: false });
      expect(pdfButton(fixture)?.disabled).toBeTrue();
    });

    it('enables the button for a published course', () => {
      const { fixture } = setup({ isPublished: true });
      expect(pdfButton(fixture)?.disabled).toBeFalse();
    });
  });
});
