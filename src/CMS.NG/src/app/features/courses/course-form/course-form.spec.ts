import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter, Router, ActivatedRoute } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';

import { CourseForm } from './course-form';
import { CourseService } from '@core/services/course.service';
import { Course } from '@core/models/course.model';

const existing: Course = {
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

function setup(routeId: string | null) {
  const serviceSpy = jasmine.createSpyObj<CourseService>('CourseService', [
    'getById',
    'create',
    'update',
    'getPartners',
    'getCourseGroups',
    'getPublishStatuses',
    'getCertifications',
    'getJobCategories',
  ]);
  serviceSpy.getById.and.returnValue(of(existing));
  serviceSpy.create.and.returnValue(of({ ...existing, pkid: 7 }));
  serviceSpy.update.and.returnValue(of(existing));
  serviceSpy.getPartners.and.returnValue(of([{ pkid: 1, name: 'Microsoft' }]));
  serviceSpy.getCourseGroups.and.returnValue(of([{ pkid: 2, description: '微軟認證' }]));
  serviceSpy.getPublishStatuses.and.returnValue(of([{ pkid: 1, description: '已上架' }]));
  serviceSpy.getCertifications.and.returnValue(
    of([{ pkid: 5, title: 'Azure Administrator', partnerName: 'Microsoft', label: 'Microsoft — Azure Administrator' }]),
  );
  serviceSpy.getJobCategories.and.returnValue(of([{ pkid: 3, description: '系統管理員' }]));

  TestBed.configureTestingModule({
    imports: [CourseForm],
    providers: [
      provideRouter([]),
      provideNoopAnimations(),
      { provide: CourseService, useValue: serviceSpy },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: { get: () => routeId } } },
      },
    ],
  });

  const fixture: ComponentFixture<CourseForm> = TestBed.createComponent(CourseForm);
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance, serviceSpy };
}

/** Fills every required control with a valid value. */
function fillRequired(component: CourseForm) {
  component['form'].patchValue({
    title: 'Azure 系統管理',
    courseId: 'AZ-104',
    prodCourseId: 'P-AZ-104',
    friendlyUrl: 'az-104',
    displayOrder: 10,
    partnerPkid: 1,
    publishStatusPkid: 1,
    scheduleOn: new Date(2026, 0, 1),
    scheduleOff: new Date(2036, 0, 1),
    hour: 35,
    listPrice: 24000,
    learningCredit: 3.5,
  });
}

describe('CourseForm (add mode)', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('starts in add mode and loads all five lookups', () => {
    const { component, serviceSpy } = setup(null);
    expect(component['isEdit']()).toBeFalse();
    expect(serviceSpy.getPartners).toHaveBeenCalled();
    expect(serviceSpy.getCourseGroups).toHaveBeenCalled();
    expect(serviceSpy.getPublishStatuses).toHaveBeenCalled();
    expect(serviceSpy.getCertifications).toHaveBeenCalled();
    expect(serviceSpy.getJobCategories).toHaveBeenCalled();
    expect(serviceSpy.getById).not.toHaveBeenCalled();
  });

  it('does not save while required fields are empty', () => {
    const { component, serviceSpy } = setup(null);
    component.save();
    expect(serviceSpy.create).not.toHaveBeenCalled();
  });

  it('enforces each required field', () => {
    const { component } = setup(null);
    fillRequired(component);
    expect(component['form'].valid).toBeTrue();

    for (const field of ['title', 'courseId', 'prodCourseId', 'friendlyUrl', 'partnerPkid', 'publishStatusPkid', 'scheduleOn', 'scheduleOff']) {
      const control = component['form'].get(field)!;
      const good = control.value;
      control.setValue(field.endsWith('Pkid') || field.startsWith('schedule') ? null : '');
      expect(component['form'].valid)
        .withContext(`${field} should be required`)
        .toBeFalse();
      control.setValue(good);
    }
  });

  it('rejects a 下架日期 earlier than 上架日期', () => {
    const { component, serviceSpy } = setup(null);
    fillRequired(component);
    component['form'].patchValue({
      scheduleOn: new Date(2026, 5, 1),
      scheduleOff: new Date(2026, 4, 1),
    });
    expect(component['form'].hasError('scheduleRange')).toBeTrue();
    component.save();
    expect(serviceSpy.create).not.toHaveBeenCalled();
  });

  it('creates a course on valid save, serializing dates with local components', () => {
    const { component, serviceSpy } = setup(null);
    fillRequired(component);
    component.save();

    expect(serviceSpy.create).toHaveBeenCalled();
    const arg = serviceSpy.create.calls.mostRecent().args[0];
    expect(arg.courseId).toBe('AZ-104');
    expect(arg.pkid).toBe(0);
    // Local 2026-01-01, not the UTC-shifted 2025-12-31 that toISOString() would give.
    expect(arg.scheduleOn).toBe('2026-01-01');
    expect(arg.scheduleOff).toBe('2036-01-01');
  });

  it('sends a null course group when none is picked', () => {
    const { component, serviceSpy } = setup(null);
    fillRequired(component);
    component.save();
    const arg = serviceSpy.create.calls.mostRecent().args[0];
    expect(arg.courseGroupPkid).toBeNull();
  });

  it('navigates to the new course detail page after create', () => {
    const { component } = setup(null);
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    fillRequired(component);
    component.save();
    expect(nav).toHaveBeenCalledWith(['/courses', 7]);
  });
});

describe('CourseForm (edit mode)', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('loads the course and patches the form', () => {
    const { component, serviceSpy } = setup('1');
    expect(serviceSpy.getById).toHaveBeenCalledWith(1);
    expect(component['isEdit']()).toBeTrue();
    expect(component['form'].controls.title.value).toBe('Azure 系統管理');
    expect(component['form'].controls.certificationPkids.value).toEqual([5]);
    expect(component['form'].controls.jobCategoryPkids.value).toEqual([3]);
  });

  it('parses the DateOnly strings to local midnight', () => {
    const { component } = setup('1');
    const on = component['form'].controls.scheduleOn.value as Date;
    expect(on.getFullYear()).toBe(2026);
    expect(on.getMonth()).toBe(0);
    expect(on.getDate()).toBe(1); // not 2025-12-31
  });

  it('updates the course on save, preserving the immutable pkid', () => {
    const { component, serviceSpy } = setup('1');
    component['form'].patchValue({ title: 'Azure 系統管理（更新）' });
    component.save();

    expect(serviceSpy.update).toHaveBeenCalled();
    const arg = serviceSpy.update.calls.mostRecent().args[0];
    expect(arg.pkid).toBe(1);
    expect(arg.title).toBe('Azure 系統管理（更新）');
  });

  it('cancel navigates back to the detail page', () => {
    const { component } = setup('1');
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    component.cancel();
    expect(nav).toHaveBeenCalledWith(['/courses', 1]);
  });
});

/**
 * Re-parents the form into a scrolling container that mirrors `.layout-content` (app.scss) —
 * the scrollport the sticky toolbar is positioned against in the real layout.
 */
function mountInScrollport(fixture: ComponentFixture<CourseForm>): HTMLElement {
  const scroller = document.createElement('div');
  scroller.style.cssText = 'height: 400px; overflow-y: auto; padding: 1.5rem;';
  document.body.appendChild(scroller);
  scroller.appendChild(fixture.nativeElement);
  fixture.detectChanges();
  return scroller;
}

describe('CourseForm (sticky action toolbar)', () => {
  beforeEach(() => TestBed.resetTestingModule());

  const modes: ReadonlyArray<readonly [string, string | null]> = [
    ['add', null],
    ['edit', '1'],
  ];

  for (const [mode, routeId] of modes) {
    it(`pins the action toolbar to the top of the scrolling content in ${mode} mode`, () => {
      const { fixture } = setup(routeId);
      const toolbar = fixture.nativeElement.querySelector('.form-toolbar') as HTMLElement | null;
      expect(toolbar).withContext('sticky toolbar wrapper').toBeTruthy();

      const style = getComputedStyle(toolbar!);
      expect(style.position).toBe('sticky');
      expect(style.top).toBe('0px');
      // Stacks above the form cards so fields scroll underneath rather than over it.
      expect(Number(style.zIndex)).toBeGreaterThan(0);
    });

    it(`keeps 儲存 and 取消 inside the pinned toolbar in ${mode} mode`, () => {
      const { fixture } = setup(routeId);
      const toolbar = fixture.nativeElement.querySelector('.form-toolbar') as HTMLElement;
      const labels = Array.from(toolbar.querySelectorAll('button')).map((b) =>
        (b.textContent ?? '').replace(/\s+/g, ''),
      );
      expect(labels).toContain('儲存');
      expect(labels).toContain('取消');
    });

    it(`keeps the toolbar pinned while the form body scrolls under it in ${mode} mode`, () => {
      const { fixture } = setup(routeId);
      const scroller = mountInScrollport(fixture);

      try {
        const toolbar = fixture.nativeElement.querySelector('.form-toolbar') as HTMLElement;
        const save = Array.from(toolbar.querySelectorAll('button')).find(
          (b) => (b.textContent ?? '').replace(/\s+/g, '') === '儲存',
        )!;

        const toolbarTopBefore = toolbar.getBoundingClientRect().top;

        scroller.scrollTop = 600;
        expect(scroller.scrollTop).withContext('the form body must actually scroll').toBeGreaterThan(0);

        // The toolbar has not moved a pixel, while the body scrolled 600px under it.
        expect(toolbar.getBoundingClientRect().top).toBeCloseTo(toolbarTopBefore, 0);

        // 儲存 is still within the scrollport — visible and clickable without scrolling back up.
        const view = scroller.getBoundingClientRect();
        const saveRect = save.getBoundingClientRect();
        expect(saveRect.top).toBeGreaterThanOrEqual(view.top);
        expect(saveRect.bottom).toBeLessThanOrEqual(view.bottom);
      } finally {
        scroller.remove();
      }
    });

    it(`scrolls the form body but not the toolbar in ${mode} mode`, () => {
      const { fixture } = setup(routeId);
      const host: HTMLElement = fixture.nativeElement;
      // Every other card is a plain, non-pinned sibling of the toolbar wrapper.
      const bodyCards = Array.from(host.querySelectorAll('.page-card')).filter(
        (c) => !c.closest('.form-toolbar'),
      );
      expect(bodyCards.length).withContext('form body cards').toBeGreaterThan(0);
      for (const card of bodyCards) {
        expect(getComputedStyle(card).position).toBe('static');
      }
    });
  }
});
